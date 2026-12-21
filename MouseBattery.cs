using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: CompilationRelaxations(8)]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: AssemblyVersion("0.0.0.0")]
internal static class Razer
{
	public class Reading
	{
		public int Percent = -1;

		public bool Charging;

		public string Name = "Razer mouse";

		public string Error;
	}

	private const ushort RAZER_VID = 5426;

	private const int REPORT_LEN = 91;

	public static bool Debug;

	private static string cachedPath;

	private static byte cachedTid;

	private static readonly object deviceLock = new object();

	public static readonly int[] Rates = new int[7] { 8000, 4000, 2000, 1000, 500, 250, 125 };

	private static bool WithDevice(Action<SafeFileHandle, byte, string> work)
	{
		lock (deviceLock)
		{
			List<string> list = new List<string>();
			if (cachedPath != null)
				list.Add(cachedPath);
			foreach (string item in Hid.EnumeratePaths())
			{
				if (!list.Contains(item))
					list.Add(item);
			}
			foreach (string item2 in list)
			{
				using (SafeFileHandle safeFileHandle = Hid.Open(item2))
				{
					ushort vid;
					ushort pid;
					if (safeFileHandle == null || !Hid.GetIds(safeFileHandle, out vid, out pid) || vid != 5426 || Hid.FeatureLength(safeFileHandle) != 91)
						continue;
					byte[] array = ((cachedPath == item2) ? new byte[1] { cachedTid } : new byte[4] { 31, 63, 255, 159 });
					byte[] array2 = array;
					foreach (byte b in array2)
					{
						if (Query(safeFileHandle, b, 7, 128, 2) != null)
						{
							cachedPath = item2;
							cachedTid = b;
							work(safeFileHandle, b, Hid.Product(safeFileHandle));
							return true;
						}
					}
				}
			}
			cachedPath = null;
			return false;
		}
	}

	public static Reading Read()
	{
		Reading r = new Reading();
		if (!WithDevice(delegate(SafeFileHandle h, byte tid, string product)
		{
			if (!string.IsNullOrEmpty(product))
				r.Name = product.Replace(" Dongle", "").Replace(" HyperSpeed", "");
			byte[] array = Query(h, tid, 7, 128, 2);
			if (array != null)
			{
				int num = array[10];
				r.Percent = ((num == 0) ? (-1) : ((int)Math.Round((double)num * 100.0 / 255.0)));
				byte[] array2 = Query(h, tid, 7, 132, 2);
				r.Charging = array2 != null && array2[10] == 1;
			}
		}) || r.Percent < 0)
			r.Error = "No response from mouse (asleep or turned off?)";
		return r;
	}

	private static byte RateCode(int hz)
	{
		switch (hz)
		{
		case 8000:
			return 1;
		case 4000:
			return 2;
		case 2000:
			return 4;
		case 1000:
			return 8;
		case 500:
			return 16;
		case 250:
			return 32;
		default:
			return 64;
		}
	}

	private static int RateHz(byte code)
	{
		switch (code)
		{
		case 1:
			return 8000;
		case 2:
			return 4000;
		case 4:
			return 2000;
		case 8:
			return 1000;
		case 16:
			return 500;
		case 32:
			return 250;
		case 64:
			return 125;
		default:
			return -1;
		}
	}

	public static int GetPollingRate()
	{
		int hz = -1;
		WithDevice(delegate(SafeFileHandle h, byte tid, string product)
		{
			byte[] array = Query(h, tid, 0, 192, 1);
			if (array != null)
				hz = RateHz(array[10]);
		});
		return hz;
	}

	public static bool SetPollingRate(int hz)
	{
		bool ok = false;
		WithDevice(delegate(SafeFileHandle h, byte tid, string product)
		{
			byte b = RateCode(hz);
			byte[] array = Query(h, tid, 0, 64, 2, 0, b);
			Thread.Sleep(100);
			byte[] array2 = Query(h, tid, 0, 64, 2, 1, b);
			ok = array != null || array2 != null;
		});
		return ok;
	}

	public static void Probe()
	{
		Debug = true;
		WithDevice(delegate(SafeFileHandle h, byte tid, string product)
		{
			Console.WriteLine("Device: " + product);
			Query(h, tid, 0, 133, 1);
			Query(h, tid, 0, 192, 1);
			byte[] args = new byte[1];
			Query(h, tid, 0, 192, 2, args);
			Query(h, tid, 0, 192, 2, 1);
			args = new byte[1];
			Query(h, tid, 4, 133, 7, args);
			Query(h, tid, 4, 133, 7, 1);
		});
	}

	public static int GetDpi()
	{
		int dpi = -1;
		WithDevice(delegate(SafeFileHandle h, byte tid, string product)
		{
			byte[] args = new byte[1];
			byte[] array = Query(h, tid, 4, 133, 7, args);
			if (array != null)
				dpi = (array[10] << 8) | array[11];
		});
		return dpi;
	}

	public static bool SetDpi(int dpi)
	{
		bool ok = false;
		WithDevice(delegate(SafeFileHandle h, byte tid, string product)
		{
			byte b = (byte)(dpi >> 8);
			byte b2 = (byte)((uint)dpi & 0xFFu);
			ok = Query(h, tid, 4, 5, 7, 0, b, b2, b, b2, 0, 0) != null;
		});
		return ok;
	}

	private static byte[] Query(SafeFileHandle h, byte tid, byte cls, byte id, byte size, params byte[] args)
	{
		byte[] array = new byte[91];
		array[2] = tid;
		array[6] = size;
		array[7] = cls;
		array[8] = id;
		for (int i = 0; i < args.Length; i++)
		{
			array[9 + i] = args[i];
		}
		byte b = 0;
		for (int i = 3; i < 89; i++)
		{
			b ^= array[i];
		}
		array[89] = b;
		for (int j = 0; j < 3; j++)
		{
			if (!Hid.HidD_SetFeature(h, array, 91))
				return null;
			Thread.Sleep(60);
			byte[] array2 = new byte[91];
			if (!Hid.HidD_GetFeature(h, array2, 91))
				return null;
			byte b2 = array2[1];
			if (array2[7] != cls || array2[8] != id)
			{
				Thread.Sleep(60);
				continue;
			}
			if (Debug)
				Console.WriteLine("class {0:X2} id {1:X2} tid {2:X2} -> status {3:X2}, args: {4}", cls, id, tid, b2, BitConverter.ToString(array2, 9, 6));
			switch (b2)
			{
			case 2:
				return array2;
			case 1:
				Thread.Sleep(80);
				break;
			default:
				return null;
			}
		}
		return null;
	}
}
internal static class Hid
{
	private struct SP_DEVICE_INTERFACE_DATA
	{
		public int cbSize;

		public Guid cls;

		public int flags;

		public IntPtr reserved;
	}

	private struct HIDD_ATTRIBUTES
	{
		public int Size;

		public ushort VendorID;

		public ushort ProductID;

		public ushort Version;
	}

	private struct HIDP_CAPS
	{
		public ushort Usage;

		public ushort UsagePage;

		public ushort InputReportByteLength;

		public ushort OutputReportByteLength;

		public ushort FeatureReportByteLength;

		[MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
		public ushort[] Reserved;

		public ushort a;

		public ushort b;

		public ushort c;

		public ushort d;

		public ushort e;

		public ushort f;

		public ushort g;

		public ushort h;

		public ushort i;

		public ushort j;
	}

	[DllImport("hid.dll")]
	private static extern void HidD_GetHidGuid(out Guid g);

	[DllImport("hid.dll", SetLastError = true)]
	public static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int len);

	[DllImport("hid.dll", SetLastError = true)]
	public static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);

	[DllImport("hid.dll")]
	private static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);

	[DllImport("hid.dll")]
	private static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);

	[DllImport("hid.dll")]
	private static extern bool HidD_FreePreparsedData(IntPtr data);

	[DllImport("hid.dll")]
	private static extern int HidP_GetCaps(IntPtr data, out HIDP_CAPS caps);

	[DllImport("hid.dll", CharSet = CharSet.Unicode)]
	private static extern bool HidD_GetProductString(SafeFileHandle h, byte[] buf, int len);

	[DllImport("setupapi.dll", CharSet = CharSet.Auto)]
	private static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr hwnd, int flags);

	[DllImport("setupapi.dll", SetLastError = true)]
	private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, int idx, ref SP_DEVICE_INTERFACE_DATA d);

	[DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
	private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int req, IntPtr info);

	[DllImport("setupapi.dll")]
	private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

	[DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
	private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

	public static IEnumerable<string> EnumeratePaths()
	{
		Guid g;
		HidD_GetHidGuid(out g);
		IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 18);
		List<string> list = new List<string>();
		try
		{
			SP_DEVICE_INTERFACE_DATA d = default(SP_DEVICE_INTERFACE_DATA);
			d.cbSize = Marshal.SizeOf(d);
			for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
			{
				int req;
				SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
				IntPtr intPtr = Marshal.AllocHGlobal(req);
				try
				{
					Marshal.WriteInt32(intPtr, (IntPtr.Size == 8) ? 8 : 6);
					if (SetupDiGetDeviceInterfaceDetail(set, ref d, intPtr, req, out req, IntPtr.Zero))
					{
						string text = Marshal.PtrToStringAuto(new IntPtr(intPtr.ToInt64() + 4));
						if (text.ToLowerInvariant().Contains("vid_1532"))
							list.Add(text);
					}
				}
				finally
				{
					Marshal.FreeHGlobal(intPtr);
				}
			}
		}
		finally
		{
			SetupDiDestroyDeviceInfoList(set);
		}
		return list;
	}

	public static SafeFileHandle Open(string path)
	{
		uint[] array = new uint[2] { 3221225472u, 0u };
		foreach (uint access in array)
		{
			SafeFileHandle safeFileHandle = CreateFile(path, access, 3u, IntPtr.Zero, 3u, 0u, IntPtr.Zero);
			if (!safeFileHandle.IsInvalid)
				return safeFileHandle;
			safeFileHandle.Dispose();
		}
		return null;
	}

	public static bool GetIds(SafeFileHandle h, out ushort vid, out ushort pid)
	{
		HIDD_ATTRIBUTES a = default(HIDD_ATTRIBUTES);
		a.Size = Marshal.SizeOf(a);
		bool result = HidD_GetAttributes(h, ref a);
		vid = a.VendorID;
		pid = a.ProductID;
		return result;
	}

	public static int FeatureLength(SafeFileHandle h)
	{
		IntPtr data;
		if (!HidD_GetPreparsedData(h, out data))
			return 0;
		try
		{
			HIDP_CAPS caps;
			HidP_GetCaps(data, out caps);
			return caps.FeatureReportByteLength;
		}
		finally
		{
			HidD_FreePreparsedData(data);
		}
	}

	public static string Product(SafeFileHandle h)
	{
		byte[] array = new byte[256];
		if (!HidD_GetProductString(h, array, array.Length))
			return null;
		string @string = Encoding.Unicode.GetString(array);
		char[] trimChars = new char[1];
		return @string.TrimEnd(trimChars);
	}
}
internal class TrayApp : ApplicationContext
{
	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string AppName = "MouseBattery";

	private const int LowWarn = 15;

	private const int NormalMs = 600000;

	private const int RetryMs = 30000;

	private DateTime lastCheck = DateTime.MinValue;

	private NotifyIcon tray = new NotifyIcon();

	private Control ui = new Control();

	private System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

	private ToolStripMenuItem startup;

	private Icon currentIcon;

	private bool warnedLow;

	private bool busy;

	private Icon mouseIcon;

	public TrayApp()
	{
		ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
		ToolStripItemCollection items = contextMenuStrip.Items;
		EventHandler onClick = delegate
		{
			Refresh();
		};
		items.Add("Refresh now", null, onClick);
		ToolStripMenuItem rateMenu = new ToolStripMenuItem("Polling rate");
		int[] rates = Razer.Rates;
		foreach (int num in rates)
		{
			int rate = num;
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(rate + " Hz");
			toolStripMenuItem.Tag = rate;
			toolStripMenuItem.Click += delegate
			{
				if (!Razer.SetPollingRate(rate))
					tray.ShowBalloonTip(3000, "Polling rate", "Couldn't change it. Is the mouse awake?", ToolTipIcon.Warning);
			};
			rateMenu.DropDownItems.Add(toolStripMenuItem);
		}
		rateMenu.DropDownOpening += delegate
		{
			int pollingRate = Razer.GetPollingRate();
			foreach (ToolStripMenuItem dropDownItem in rateMenu.DropDownItems)
			{
				dropDownItem.Checked = (int)dropDownItem.Tag == pollingRate;
			}
		};
		contextMenuStrip.Items.Add(rateMenu);
		ToolStripMenuItem dpiMenu = new ToolStripMenuItem("DPI");
		rates = new int[6] { 400, 800, 1200, 1600, 3200, 6400 };
		foreach (int num2 in rates)
		{
			int dpi = num2;
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(dpi + " DPI");
			toolStripMenuItem.Tag = dpi;
			toolStripMenuItem.Click += delegate
			{
				ApplyDpi(dpi);
			};
			dpiMenu.DropDownItems.Add(toolStripMenuItem);
		}
		dpiMenu.DropDownItems.Add(new ToolStripSeparator());
		ToolStripMenuItem custom = new ToolStripMenuItem("Custom...");
		custom.Click += delegate
		{
			int dpi3 = Razer.GetDpi();
			int num3 = AskDpi((dpi3 > 0) ? dpi3 : 1600);
			if (num3 > 0)
				ApplyDpi(num3);
		};
		dpiMenu.DropDownItems.Add(custom);
		dpiMenu.DropDownOpening += delegate
		{
			int dpi2 = Razer.GetDpi();
			bool flag = false;
			foreach (ToolStripItem dropDownItem2 in dpiMenu.DropDownItems)
			{
				ToolStripMenuItem toolStripMenuItem2 = dropDownItem2 as ToolStripMenuItem;
				if (toolStripMenuItem2 != null && toolStripMenuItem2.Tag != null)
				{
					toolStripMenuItem2.Checked = (int)toolStripMenuItem2.Tag == dpi2;
					if (toolStripMenuItem2.Checked)
						flag = true;
				}
			}
			custom.Checked = dpi2 > 0 && !flag;
			custom.Text = (custom.Checked ? ("Custom... (" + dpi2 + " DPI)") : "Custom...");
		};
		contextMenuStrip.Items.Add(dpiMenu);
		startup = new ToolStripMenuItem("Start with Windows", null, delegate
		{
			ToggleStartup();
		});
		startup.Checked = IsStartup();
		contextMenuStrip.Items.Add(startup);
		contextMenuStrip.Items.Add(new ToolStripSeparator());
		contextMenuStrip.Items.Add("Exit", null, delegate
		{
			tray.Visible = false;
			Application.Exit();
		});
		tray.ContextMenuStrip = contextMenuStrip;
		tray.MouseClick += delegate(object s, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
				Refresh();
		};
		tray.MouseMove += delegate
		{
			if ((DateTime.Now - lastCheck).TotalSeconds >= 30.0)
				Refresh();
		};
		tray.Text = "Mouse battery: checking...";
		ui.CreateControl();
		IntPtr handle = ui.Handle;
		SetIcon(-1, false);
		tray.Visible = true;
		timer.Interval = 600000;
		timer.Tick += delegate
		{
			Refresh();
		};
		timer.Start();
		Refresh();
	}

	private void Refresh()
	{
		if (busy)
			return;
		busy = true;
		lastCheck = DateTime.Now;
		ThreadPool.QueueUserWorkItem(delegate
		{
			Razer.Reading r;
			try
			{
				r = Razer.Read();
			}
			catch (Exception ex)
			{
				r = new Razer.Reading();
				r.Error = ex.Message;
			}
			try
			{
				ui.BeginInvoke((MethodInvoker)delegate
				{
					Show(r);
					busy = false;
				});
			}
			catch
			{
				busy = false;
			}
		});
	}

	private void Show(Razer.Reading r)
	{
		SetIcon(r.Percent, r.Charging);
		timer.Interval = ((r.Percent < 0) ? 30000 : 600000);
		string text = ((r.Percent >= 0) ? (r.Name + ": " + r.Percent + "%" + (r.Charging ? " (charging)" : "")) : (r.Name + ": " + (r.Error ?? "asleep")));
		tray.Text = ((text.Length > 63) ? text.Substring(0, 63) : text);
		if (r.Percent >= 0 && r.Percent <= 15 && !r.Charging && !warnedLow)
		{
			warnedLow = true;
			tray.ShowBalloonTip(5000, "Mouse battery low", r.Name + " is at " + r.Percent + "%.", ToolTipIcon.Warning);
		}
		if (r.Charging || r.Percent > 20)
			warnedLow = false;
	}

	private void ApplyDpi(int dpi)
	{
		if (!Razer.SetDpi(dpi))
			tray.ShowBalloonTip(3000, "DPI", "Couldn't change it. Is the mouse awake?", ToolTipIcon.Warning);
	}

	private static int AskDpi(int current)
	{
		using (Form form = new Form())
		{
			form.Text = "Custom DPI";
			form.FormBorderStyle = FormBorderStyle.FixedDialog;
			form.MaximizeBox = false;
			form.MinimizeBox = false;
			form.StartPosition = FormStartPosition.CenterScreen;
			form.ClientSize = new Size(240, 90);
			form.TopMost = true;
			form.ShowIcon = false;
			Label label = new Label();
			label.Text = "DPI (100 - 35000):";
			label.SetBounds(12, 14, 120, 20);
			NumericUpDown i = new NumericUpDown();
			i.Minimum = 100m;
			i.Maximum = 35000m;
			i.Increment = 50m;
			i.Value = Math.Max(100, Math.Min(35000, current));
			i.SetBounds(135, 11, 90, 22);
			Button button = new Button();
			button.Text = "Set";
			button.DialogResult = DialogResult.OK;
			button.SetBounds(70, 52, 75, 26);
			Button button2 = new Button();
			button2.Text = "Cancel";
			button2.DialogResult = DialogResult.Cancel;
			button2.SetBounds(150, 52, 75, 26);
			form.Controls.AddRange(new Control[4] { label, i, button, button2 });
			form.AcceptButton = button;
			form.CancelButton = button2;
			form.Shown += delegate
			{
				i.Select(0, i.Text.Length);
				i.Focus();
			};
			return (form.ShowDialog() == DialogResult.OK) ? ((int)i.Value) : 0;
		}
	}

	private void SetIcon(int percent, bool charging)
	{
		if (percent < 0)
		{
			if (mouseIcon == null)
			{
				using (Stream stream = typeof(TrayApp).Assembly.GetManifestResourceStream("mouse.ico"))
				{
					if (stream != null)
						mouseIcon = new Icon(stream, SystemInformation.SmallIconSize);
				}
			}
			if (mouseIcon != null)
			{
				tray.Icon = mouseIcon;
				return;
			}
		}
		Color color = ((percent < 0) ? Color.Gray : (charging ? Color.FromArgb(80, 170, 255) : ((percent > 50) ? Color.FromArgb(90, 220, 90) : ((percent <= 20) ? Color.FromArgb(255, 70, 70) : Color.FromArgb(255, 200, 40)))));
		string text = ((percent < 0) ? "?" : ((percent >= 100) ? "F" : percent.ToString()));
		using (Bitmap bitmap = new Bitmap(32, 32))
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
				graphics.Clear(Color.Transparent);
				float emSize = ((text.Length >= 2) ? 19f : 24f);
				using (Font font = new Font("Segoe UI", emSize, FontStyle.Bold, GraphicsUnit.Pixel))
					using (Brush brush = new SolidBrush(color))
						using (StringFormat stringFormat = new StringFormat())
						{
							stringFormat.Alignment = StringAlignment.Center;
							stringFormat.LineAlignment = StringAlignment.Center;
							graphics.DrawString(text, font, brush, new RectangleF(-2f, 0f, 36f, 30f), stringFormat);
						}
				int width = ((percent >= 0) ? ((int)Math.Round((double)(30 * percent) / 100.0)) : 0);
				using (Brush brush = new SolidBrush(Color.FromArgb(70, 70, 70)))
					graphics.FillRectangle(brush, 1, 28, 30, 4);
				using (Brush brush = new SolidBrush(color))
					graphics.FillRectangle(brush, 1, 28, width, 4);
				IntPtr hicon = bitmap.GetHicon();
				Icon icon = currentIcon;
				currentIcon = (Icon)Icon.FromHandle(hicon).Clone();
				DestroyIcon(hicon);
				tray.Icon = currentIcon;
				if (icon != null)
					icon.Dispose();
			}
	}

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(IntPtr h);

	private bool IsStartup()
	{
		using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
			return registryKey != null && registryKey.GetValue("MouseBattery") != null;
	}

	private void ToggleStartup()
	{
		using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true))
		{
			if (IsStartup())
				registryKey.DeleteValue("MouseBattery", false);
			else
				registryKey.SetValue("MouseBattery", "\"" + Application.ExecutablePath + "\"");
		}
		startup.Checked = IsStartup();
	}

	[STAThread]
	private static void Main(string[] args)
	{
		if (args.Length > 0 && args[0] == "--probe")
		{
			Razer.Probe();
			return;
		}
		if (args.Length > 1 && args[0] == "--set-dpi")
		{
			Razer.Debug = true;
			Console.WriteLine("set " + args[1] + ": " + Razer.SetDpi(int.Parse(args[1])));
			Thread.Sleep(300);
			Console.WriteLine("now: " + Razer.GetDpi());
			return;
		}
		if (args.Length > 1 && args[0] == "--set-rate")
		{
			Razer.Debug = true;
			Console.WriteLine("set " + args[1] + ": " + Razer.SetPollingRate(int.Parse(args[1])));
			Thread.Sleep(300);
			Console.WriteLine("now: " + Razer.GetPollingRate());
			return;
		}
		if (args.Length > 0 && args[0] == "--test")
		{
			Razer.Debug = true;
			Razer.Reading reading = Razer.Read();
			Console.WriteLine((reading.Percent < 0) ? ("No reading: " + reading.Error) : (reading.Name + ": " + reading.Percent + "%" + (reading.Charging ? " charging" : "")));
			return;
		}
		bool createdNew;
		using (new Mutex(true, "MouseBatteryTray", out createdNew))
		{
			if (createdNew)
			{
				Application.EnableVisualStyles();
				Application.Run(new TrayApp());
			}
		}
	}
}

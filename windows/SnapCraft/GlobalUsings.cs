// WinForms is referenced only for the tray NotifyIcon, but its implicit
// System.Drawing / System.Windows.Forms usings collide with WPF types.
// These aliases make the WPF meaning win for bare type names project-wide.
// Code that needs the System.Drawing equivalents qualifies them explicitly.
global using Point = System.Windows.Point;
global using Size = System.Windows.Size;
global using Color = System.Windows.Media.Color;
global using Pen = System.Windows.Media.Pen;
global using Brush = System.Windows.Media.Brush;
global using Brushes = System.Windows.Media.Brushes;
global using FontFamily = System.Windows.Media.FontFamily;
global using Image = System.Windows.Controls.Image;
global using Cursors = System.Windows.Input.Cursors;
global using MouseEventArgs = System.Windows.Input.MouseEventArgs;
global using KeyEventArgs = System.Windows.Input.KeyEventArgs;
global using ColorConverter = System.Windows.Media.ColorConverter;
global using FlowDirection = System.Windows.FlowDirection;
global using Clipboard = System.Windows.Clipboard;
global using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
global using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
global using BitmapFrame = System.Windows.Media.Imaging.BitmapFrame;
global using HorizontalAlignment = System.Windows.HorizontalAlignment;
global using VerticalAlignment = System.Windows.VerticalAlignment;
global using MessageBox = System.Windows.MessageBox;
global using Application = System.Windows.Application;
global using TextBox = System.Windows.Controls.TextBox;
global using Button = System.Windows.Controls.Button;
global using Label = System.Windows.Controls.Label;
global using CheckBox = System.Windows.Controls.CheckBox;
global using ComboBox = System.Windows.Controls.ComboBox;
global using Orientation = System.Windows.Controls.Orientation;
global using MenuItem = System.Windows.Controls.MenuItem;
global using TabControl = System.Windows.Controls.TabControl;
global using TabItem = System.Windows.Controls.TabItem;
global using RadioButton = System.Windows.Controls.RadioButton;
global using ProgressBar = System.Windows.Controls.ProgressBar;
global using ListBox = System.Windows.Controls.ListBox;
global using GroupBox = System.Windows.Controls.GroupBox;

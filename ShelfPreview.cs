using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text;

namespace VineDock {
    internal sealed class ShelfPreview:Form {
        internal static string ReadExcerpt(string path) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(Array.IndexOf(new[]{".txt",".md",".csv",".log",".json",".xml",".ini"},ext)<0)return null;
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(input,Encoding.UTF8,true)){
                char[] buffer=new char[8193];
                int size=reader.ReadBlock(buffer,0,buffer.Length);
                return new string(buffer,0,Math.Min(8192,size))+(size>8192?"\r\n… 仅预览前 8192 个字符":"");
            }
        }
        static void AwaitAction(object action)
        {
            Type ext = Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            if (ext == null || action == null) throw new InvalidOperationException();
            MethodInfo method = ext.GetMethods().First(m => m.Name == "AsTask" && !m.IsGenericMethodDefinition &&
                m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncAction");
            var task = (Task)method.Invoke(null, new[] { action });
            if (!task.Wait(4000)) throw new TimeoutException();
        }

        // First page of a PDF through Windows' own PDF renderer. Nothing is uploaded and no external
        // program is launched; failure simply falls back to file metadata.
        static Bitmap RenderPdfFirstPage(string path, out string note)
        {
            note = "PDF 首页暂时无法渲染，仅显示文件信息。";
            try
            {
                Type fileType = Rt.Winrt("Windows.Storage.StorageFile");
                Type pdfType = Rt.Winrt("Windows.Data.Pdf.PdfDocument");
                Type streamType = Rt.Winrt("Windows.Storage.Streams.InMemoryRandomAccessStream");
                Type readerType = Rt.Winrt("Windows.Storage.Streams.DataReader");
                if (fileType == null || pdfType == null || streamType == null || readerType == null) return null;
                object file = Rt.CallStaticAsync(fileType, "GetFileFromPathAsync", path);
                object doc = Rt.CallStaticAsync(pdfType, "LoadFromFileAsync", file);
                if (doc == null) return null;
                object page = Rt.Call(doc, "GetPage", (uint)0);
                object stream = Activator.CreateInstance(streamType);
                AwaitAction(Rt.Call(page, "RenderToStreamAsync", stream));
                uint size = Convert.ToUInt32(Rt.Get(stream, "Size"));
                if (size == 0 || size > 24 * 1024 * 1024) return null;
                object input = Rt.Call(stream, "GetInputStreamAt", (uint)0);
                object reader = Activator.CreateInstance(readerType, input);
                Rt.CallAsync(reader, "LoadAsync", size);
                byte[] bytes = new byte[size];
                Rt.Call(reader, "ReadBytes", bytes);
                using (var ms = new MemoryStream(bytes))
                using (var source = Image.FromStream(ms, false, false))
                {
                    if ((long)source.Width * source.Height > 32000000) return null;
                    double ratio = Math.Min(1.0, Math.Min(1600.0 / source.Width, 1200.0 / source.Height));
                    note = "PDF 首页 · " + source.Width + "×" + source.Height;
                    return new Bitmap(source, Math.Max(1, (int)(source.Width * ratio)), Math.Max(1, (int)(source.Height * ratio)));
                }
            }
            catch { return null; }
        }

        internal ShelfPreview(string path){
            Text=Path.GetFileName(path)+"  ·  快速预览";
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize=new Size(Math.Min(760,area.Width-60),Math.Min(540,area.Height-100));
            ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.CenterParent;KeyPreview=true;
            Font=Typography.Text(10f);Padding=new Padding(16);
            var pal=VineWidget.Themes.Get(SetUi.ThemeSetting());
            BackColor=Color.FromArgb(255,pal.Window);ForeColor=pal.Text;
            var caption=new Label{Dock=DockStyle.Top,UseMnemonic=false,AutoEllipsis=true,Height=Font.Height*3,Text="正在读取文件信息…"};
            var body=new TextBox{Dock=DockStyle.Fill,Multiline=true,BorderStyle=BorderStyle.None,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=BackColor,ForeColor=ForeColor};
            var picture=new PictureBox{Dock=DockStyle.Fill,Visible=false,SizeMode=PictureBoxSizeMode.Zoom};
            Controls.Add(body);Controls.Add(picture);Controls.Add(caption);
            KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape || e.KeyCode==Keys.Space){e.SuppressKeyPress=true;Close();}};
            FormClosed+=delegate{if(picture.Image!=null)picture.Image.Dispose();};
            Shown+=async delegate{
                try {
                    string info=null,excerpt=null,note=null;
                    Bitmap image=null;
                    int kind=FlashDocs.PreviewKind(path);
                    await Task.Run(delegate {
                        var f=new FileInfo(path);
                        bool folder=Directory.Exists(path);
                        info=(folder?"文件夹":f.Length.ToString("N0")+" 字节")+"   ·   "+File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm")+"\r\n"+path;
                        if(folder)return;
                        if(kind==0)excerpt=ReadExcerpt(path);
                        else if(kind==1 && f.Length<=24*1024*1024)
                            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                            using(var source=Image.FromStream(stream,false,false)){
                                if((long)source.Width*source.Height>32000000)return;
                                double ratio=Math.Min(1.0,Math.Min(1600.0/source.Width,1200.0/source.Height));
                                image=new Bitmap(source,Math.Max(1,(int)(source.Width*ratio)),Math.Max(1,(int)(source.Height*ratio)));
                            }
                        else if(kind==2){image=RenderPdfFirstPage(path,out note);if(image!=null)info="PDF 首页   ·   "+info;}
                        else note=FlashDocs.MetadataNote(path);
                    });
                    if(IsDisposed || !Visible){if(image!=null)image.Dispose();return;}
                    caption.Text=info;
                    if(image!=null){body.Visible=false;picture.Image=image;picture.Visible=true;}
                    else body.Text=excerpt??note??FlashDocs.MetadataNote(path);
                }catch(Exception){if(!IsDisposed)caption.Text="暂时无法读取此文件，请检查路径或访问权限。";}
            };
        }
    }
}
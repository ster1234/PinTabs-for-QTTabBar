// QTTabBar 2048 beta 2, Japanese UI. See README.md for build and rollback.
using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QTPlugin;

[assembly:System.Reflection.AssemblyTitle("PinTabs for QTTabBar")]
[assembly:System.Reflection.AssemblyVersion("1.9.0.0")]
namespace PinTabsForQTTabBar.NavigationPane {
    [Plugin(PluginType.Background,"PinTabs","PinTabs project","1.9","ピン留めとよく使うフォルダー、ホーム、ギャラリー、PC、光学ドライブ、ネットワークを中クリックで右隣の背景タブに開く")]
    public sealed class PinTabs : IPluginClient {
        [StructLayout(LayoutKind.Sequential)] struct Point { public int x,y; }
        [StructLayout(LayoutKind.Sequential)] struct Mouse { public Point pt; public IntPtr hwnd; }
        delegate IntPtr Handler(int code,IntPtr msg,IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int type,Handler callback,IntPtr module,uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,IntPtr pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
        [DllImport("user32.dll")] static extern short GetKeyState(int key);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr hwnd,uint obj,ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible acc);
        static string Class(IntPtr h){
            var b=new StringBuilder(128);GetClassName(h,b,b.Capacity);return b.ToString();
        }
        IPluginServer server;
        IntPtr root,hook;
        Handler callback;
        GCHandle keepAlive;
        Control queue;
        string pending;
        Point start;
        bool checking;

        public void Open(IPluginServer s,QTPlugin.Interop.IShellBrowser browser){
            try {
                if(hook!=IntPtr.Zero || s.OwnerIsDesktopTool)return;
                root=s.ExplorerHandle;
                uint tid=GetCurrentThreadId();
                if(Class(root)!="CabinetWClass" || GetWindowThreadProcessId(root,IntPtr.Zero)!=tid)return;
                server=s;
                queue=new Control();queue.CreateControl();
                callback=Filter;
                keepAlive=GCHandle.Alloc(callback);
                // WH_MOUSE only on this Explorer UI thread. Never WH_MOUSE_LL.
                hook=SetWindowsHookEx(7,callback,IntPtr.Zero,tid);
                if(hook==IntPtr.Zero)Close(EndCode.Unloaded);
            }catch(Exception){Close(EndCode.Unloaded);}
        }
        public void Close(EndCode why){
            server=null;pending=null;
            if(hook==IntPtr.Zero || UnhookWindowsHookEx(hook)){
                hook=IntPtr.Zero;
                if(keepAlive.IsAllocated)keepAlive.Free();
            }
            if(queue!=null){queue.Dispose();queue=null;}
        }
        const string BeginQA="クイック アクセスの開始 - ", EndQA="クイック アクセスの終了 - ";
        const string PinSuffix=" (ピン留め)";
        // Look only at siblings. A folder expanded under a pin or PC is outside this group.
        static bool Boundary(IntPtr tree, IntPtr row, Accessibility.IAccessible a, bool forward){
            for(int n=0;n<128;n++){
                row=SendMessage(tree,0x110A,(IntPtr)(forward?1:2),row);
                if(row==IntPtr.Zero)return false;
                int id=SendMessage(tree,0x112B,row,IntPtr.Zero).ToInt32();
                if(id<=0)return false;
                string s=a.get_accName(id);
                if(String.IsNullOrEmpty(s))return false;
                if(s.StartsWith(forward?EndQA:BeginQA,StringComparison.Ordinal))return true;
                if(s.StartsWith(forward?BeginQA:EndQA,StringComparison.Ordinal))return false;
                if(!forward && s.EndsWith(PinSuffix,StringComparison.Ordinal))return true;
            }
            return false;
        }
        static string QuickAccess(IntPtr tree,IntPtr row,Accessibility.IAccessible a,string label){
            if(String.IsNullOrWhiteSpace(label))return null;
            bool pinned=label.EndsWith(PinSuffix,StringComparison.Ordinal);
            bool start=label.StartsWith(BeginQA,StringComparison.Ordinal);
            bool end=label.StartsWith(EndQA,StringComparison.Ordinal);
            if(!pinned&&!start&&!end){
                if(!Boundary(tree,row,a,false)||!Boundary(tree,row,a,true))return null;
            }
            if(start)label=label.Substring(BeginQA.Length);
            if(end)label=label.Substring(EndQA.Length);
            if(pinned)label=label.Substring(0,label.Length-PinSuffix.Length);
            if(String.IsNullOrWhiteSpace(label))return null;
            return pinned?label:"\u0001"+label;
        }

        [StructLayout(LayoutKind.Sequential)] struct Hit { public Point point; public uint flags; public IntPtr item; }
        [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern IntPtr HitTest(IntPtr hwnd,int msg,IntPtr param,ref Hit hit);
        [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr param,IntPtr item);
        // Keep nested filesystem folders with identical names out of the shell-root rules.
        static string Extra(Mouse m,string label,IntPtr item){
            if(String.IsNullOrEmpty(label))return null;
            string path=null;
            switch(label){
                case "ホーム":path="::{F874310E-B6B7-47DC-BC84-B9E6B38F5903}";break;
                case "ギャラリー":path="::{E88865EA-0E1C-4E20-9AA6-EDCD0212C87C}";break;
                case "PC":path="::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";break;
                case "ネットワーク":path="::{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}";break;
                default:
                    var match=System.Text.RegularExpressions.Regex.Match(label,@"^(?:DVD|CD|BD)[^(]*\(([A-Z]):\)");
                    if(!match.Success||match.Groups[1].Value=="C")return null;
                    path=match.Groups[1].Value+@":\";
                    if(new System.IO.DriveInfo(path).DriveType!=System.IO.DriveType.CDRom)return null;
                    break;
            }
            IntPtr parent=SendMessage(m.hwnd,0x110A,(IntPtr)3,item);
            if(path.StartsWith("::",StringComparison.Ordinal) && parent!=IntPtr.Zero &&
               parent!=SendMessage(m.hwnd,0x110A,IntPtr.Zero,IntPtr.Zero))return null;
            return "\0"+path;
        }

        // WH_MOUSE can arrive before activation. Bind to the receiving QT window.
        bool OwnWindow(){
            return server!=null && root!=IntPtr.Zero && IsWindowVisible(root) && IsWindowEnabled(root)
                && GetWindowThreadProcessId(root,IntPtr.Zero)==GetCurrentThreadId();
        }
        [StructLayout(LayoutKind.Sequential)] struct Rect{public int l,t,r,b;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
        [DllImport("user32.dll")] static extern bool GetPhysicalCursorPos(out Point p);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);
        string Target(Mouse m){
            if(!OwnWindow()||GetAncestor(m.hwnd,2)!=root||Class(m.hwnd)!="SysTreeView32")return null;
            foreach(int k in new[]{1,2,16,17,18,91,92})if(GetKeyState(k)<0)return null;
            IntPtr h=GetAncestor(m.hwnd,1);
            while(h!=IntPtr.Zero && h!=root && Class(h)!="NamespaceTreeControl")h=GetAncestor(h,1);
            if(h==root||h==IntPtr.Zero)return null;
            Point cursor;Rect wr,cr;
            IntPtr prev=SetThreadDpiAwarenessContext(new IntPtr(-4));
            try{
                if(!GetPhysicalCursorPos(out cursor)||!GetWindowRect(m.hwnd,out wr))return null;
            }finally{SetThreadDpiAwarenessContext(prev);}
            prev=SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(m.hwnd));
            try{if(!GetClientRect(m.hwnd,out cr))return null;}finally{SetThreadDpiAwarenessContext(prev);}
            if(wr.r<=wr.l||wr.b<=wr.t)return null;
            // Physical bounds vs tree client units. Use height for both axes:
            // this navigation tree has a vertical scrollbar outside the client width.
            if(cursor.x<wr.l||cursor.x>=wr.r||cursor.y<wr.t||cursor.y>=wr.b||cr.b<=0)return null;
            Hit hit=new Hit();
            hit.point.x=(cursor.x-wr.l)*cr.b/(wr.b-wr.t);
            hit.point.y=(cursor.y-wr.t)*cr.b/(wr.b-wr.t);
            IntPtr item=HitTest(m.hwnd,0x1111,IntPtr.Zero,ref hit);
            if(item==IntPtr.Zero||(hit.flags&16)!=0)return null;
            // Resolve the exact row inside the receiving tree, even on mixed-DPI desktops.
            int id=SendMessage(m.hwnd,0x112B,item,IntPtr.Zero).ToInt32();
            if(id<=0)return null;
            Guid iid=typeof(Accessibility.IAccessible).GUID;
            Accessibility.IAccessible a;
            if(AccessibleObjectFromWindow(m.hwnd,0xfffffffc,ref iid,out a)!=0||a==null)return null;
            if(Convert.ToInt32(a.get_accRole(id))!=36)return null;
            string label=a.get_accName(id);
            return QuickAccess(m.hwnd,item,a,label)??Extra(m,label,item);
        }
        IntPtr Filter(int code,IntPtr msg,IntPtr data){
            long kind=msg.ToInt64();
            if(code==0 && server!=null && !checking && (kind==0x207||kind==0x208||kind==0x209)){
                bool eat=false;
                try {
                    checking=true;
                    Mouse m=(Mouse)Marshal.PtrToStructure(data,typeof(Mouse));
                    if(kind!=0x208){
                        pending=Target(m);start=m.pt;eat=pending!=null;
                    }else if(pending!=null){
                        eat=true;
                        string name=pending;pending=null;
                        if(Math.Abs(m.pt.x-start.x)<=4 && Math.Abs(m.pt.y-start.y)<=4 && Target(m)==name)
                            queue.BeginInvoke(new Action(()=>OpenRight(name)));
                    }
                }catch(Exception){pending=null;}
                finally{checking=false;}
                if(eat)return new IntPtr(1);
            }
            return CallNextHookEx(hook,code,msg,data);
        }
        // Never cache the pin list. Re-check membership at dispatch, including
        // after reordering or removing a pin. Never invoke a Shell verb.
        internal static bool IsPinned(dynamic item){
            // Read the live Shell property first. Building a context menu can load extensions.
            try {
                object flag=item.ExtendedProperty("System.Home.IsPinned");
                if(flag is bool)return (bool)flag;
            }catch(COMException){}
            foreach(dynamic verb in item.Verbs()){
                string v=verb.Name;
                if(v!=null && v.StartsWith("クイック アクセスからピン留めを外す",StringComparison.Ordinal))return true;
            }
            return false;
        }
        internal static string Resolve(string name){
            bool frequent=name[0]=='\u0001';
            if(frequent)name=name.Substring(1);
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic qa=shell.NameSpace("shell:::{679F85CB-0220-4080-B29B-5540CC05AAB6}");
            string path=null;
            foreach(dynamic item in qa.Items()){
                if((string)item.Name!=name||!item.IsFolder||!item.IsFileSystem)continue;
                if(IsPinned(item)==frequent)continue;
                if(frequent && !System.IO.Directory.Exists((string)item.Path))continue;
                if(path!=null)return null; // Never guess between identical display names.
                path=item.Path;
            }
            return path;
        }
        void OpenRight(string name){
            try{
                if(!OwnWindow()||server.ExplorerHandle!=root)return;
                ITab current=server.SelectedTab;
                if(current==null)return;
                int id=current.ID;
                string path=name[0]==0?name.Substring(1):Resolve(name);
                if(String.IsNullOrEmpty(path)||!OwnWindow()||server.ExplorerHandle!=root||server.SelectedTab.ID!=id)return;
                foreach(ITab tab in server.GetTabs())
                    if(String.Equals((tab.Path??"").TrimEnd('\\'),path.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return;
                server.CreateTab(new Address(path),current.Index+1,false,false);
            }catch(Exception){ /* Never retry a command or navigate the current tab. */ }
        }
        public bool HasOption {get{return false;}}
        public void OnOption(){}
        public void OnMenuItemClick(MenuType type,string text,ITab tab){}
        public void OnShortcutKeyPressed(int i){}
        public bool QueryShortcutKeys(out string[] keys){keys=null;return false;}
    }
}

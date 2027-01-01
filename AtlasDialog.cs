using static Kisiler.Style;
using static Kisiler.AtlasTree;

namespace Kisiler;

internal sealed class AtlasDialog:FarmDialog
{
    readonly Dashboard app;
    internal readonly AtlasCanvas tree=new();
    readonly TextBox search=new(){Name="search",BackColor=C("202627"),ForeColor=Light,BorderStyle=BorderStyle.FixedSingle};
    readonly Panel side=new(){AutoScroll=true,BackColor=C("1c2122"),TabIndex=2};
    readonly Stack<FarmProfile> history=new();
    readonly System.Windows.Forms.Label count,status,found;
    readonly Button undo,save;
    readonly int sideW;
    int pending=-1;
    // A choice reached via search or the summary may still need a parent choice.
    (int Index,int Option)? deferred;
    internal FarmProfile Read()=>tree.Draft;
    internal AtlasDialog(Control owner,Dashboard dashboard,int width=1128,int height=828):base(owner,"Expedition passives",
        "Click to allocate a path. Right-click to remove a branch. Scroll to zoom.",width,height)
    {
        app=dashboard;tree.Draft=app.Profile;
        page.AutoScroll=false;
        sideW=wide<900?284:338;
        int left=wide-sideW-16,high=(int)(page.Height/scale);
        int searchW=Math.Min(236,Math.Max(88,left-239));
        search.PlaceholderText="Search passives or effects";
        search.AccessibleName=search.PlaceholderText;search.TabIndex=0;
        Add(page,search,13,5,searchW,30);
        found=LabelAt(page,"",searchW+20,1,Math.Max(0,left-searchW-155),29,Sub,0);
        Button Tool(string name,string text,int x,int width,Action act){
            var b=new Button{Name=name,Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,BackColor=Line,TabIndex=3+page.Controls.Count};
            b.FlatAppearance.BorderColor=C("485052");b.Click+=(_,_)=>act();Add(page,b,x,1,width,30);return b;
        }
        Tool("minus","−",left-131,32,()=>tree.Zoom(.8f));
        Tool("fit","Fit",left-95,58,tree.Fit);
        Tool("plus","+",left-33,32,()=>tree.Zoom(1.25f));
        tree.TabIndex=1;tree.Activate=ActivateNode;tree.Inspect=i=>InspectNode(i);
        Add(page,tree,12,40,left-13,high-51);
        count=LabelAt(this,"",wide-sideW-4,12,sideW-12,32,Mint,2,true);
        Add(page,side,left+10,0,sideW-6,high-11);
        bool narrow=wide<820;
        var example=ActionButton("example",narrow?"Preset":"Load example",12,narrow?72:158);
        example.AccessibleName="Load the 24-point example from the screenshot";
        var clear=ActionButton("reset","Reset",narrow?91:177,78);
        undo=ActionButton("undo","Undo",narrow?176:262,78);
        status=LabelAt(footer,"",narrow?261:349,3,wide-(narrow?523:611),57,Sub,0);
        status.Name="status";
        Cancel("Cancel",wide-247);
        save=ActionButton("save","Save",wide-140,126,true);
        save.Click+=(_,_)=>Save();
        example.Click+=(_,_)=>{Change(Example(Read()));InspectNode(-1);};
        clear.Click+=(_,_)=>{Change(Clear(Read()));InspectNode(-1);};
        undo.Click+=(_,_)=>Undo();
        search.TextChanged+=(_,_)=>{
            string query=search.Text.Trim();
            tree.Matches=query.Length==0?[]:Enumerable.Range(0,Nodes.Length).Where(i=>Matches(i,query)).ToArray();
            found.Text=query==""?"":tree.Matches.Length==0?"No match":tree.Matches.Length+(tree.Matches.Length==1?" result":" results");
            search.AccessibleDescription=found.Text;
            if(tree.Matches.Length>0)InspectNode(tree.Matches[0]);else {tree.Invalidate();if(query.Length!=0)InspectNode(-1);}
        };
        RefreshSide();
        Shown+=(_,_)=>tree.Focus();
    }
    void Save(){
        if(pending>=0)return;
        if(!app.ApplyProfile(Read())){
            status.ForeColor=C("ffad8b");status.Text="Could not save. Retry.";
            if(wide<820)MessageBox.Show(this,status.Text,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }
        Finish(DialogResult.OK);
    }
    void Change(FarmProfile next){
        if(Read()!=next){history.Push(Read());tree.Draft=next;}
    }
    void Undo(){
        if(!history.TryPop(out var f))return;
        tree.Draft=f;InspectNode(-1);
    }
    internal void InspectNode(int i,int target=-1){
        deferred=null;
        pending=target;tree.Selected=i;
        if(i>=0)tree.Reveal(i);else tree.Invalidate();
        RefreshSide();
    }
    internal void ActivateNode(int i,bool remove){
        var f=Read();
        if(remove||Has(f.TreeMask,i)&&Nodes[i].Example==0){
            Change(Remove(f,i));InspectNode(i);return;
        }
        int first=RequiredChoice(f,i);
        if(Nodes[first].Example!=0){InspectNode(first,Has(f.TreeMask,i)?-1:i);return;}
        Change(Allocate(f,i));InspectNode(i);
    }
    void Choose(int i,int choice){
        int first=RequiredChoice(Read(),i);
        if(first!=i){
            InspectNode(first,i);
            deferred=(i,choice);
            tree.Focus();
            return;
        }
        int target=pending;
        var f=Allocate(Read(),i,choice);
        if(deferred is {} next&&target==next.Index){
            f=Allocate(f,next.Index,next.Option);
            Change(f);tree.Focus();InspectNode(next.Index);return;
        }
        if(target>=0&&target!=i&&Nodes[target].Example==0)f=Allocate(f,target);
        Change(f);
        tree.Focus();
        if(target>=0&&target!=i&&Nodes[target].Example!=0)InspectNode(target,target);
        else InspectNode(target>=0?target:i);
    }
    void RefreshSide(){
        var f=Read();
        count.Text=$"{f.Points} / 24   ·   "+(24-f.Points)+" left";
        undo.Enabled=history.Count>0;
        save.Enabled=pending<0;
        status.Text=pending>=0?"Choose an option or go back.":
            app.ProfileError?"Unreadable file. Review the tree.":
            f==app.Profile?"Saved on this device.":"Unsaved";
        status.ForeColor=app.ProfileError||pending>=0?Gold:Sub;
        side.SuspendLayout();
        try{
            while(side.Controls.Count>0)side.Controls[0].Dispose();
            side.AutoScrollPosition=Point.Empty;
            int width=sideW-50,y=9;
            void LineOf(string text,int h,Color color,int face=1){
                var line=LabelAt(side,text,14,y,width,h,color,face);
                int needed=TextRenderer.MeasureText(text,line.Font,new Size(line.Width,int.MaxValue),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+S(5);
                line.Height=Math.Max(line.Height,needed);
                y+=(int)Math.Ceiling(line.Height/scale);
            }
            Button Row(string key,string title,int h,Action act,bool hot=false){
                var b=new Button{Name=key,Text=title,FlatStyle=FlatStyle.Flat,TextAlign=ContentAlignment.MiddleLeft,
                    Padding=new(S(7),0,S(3),0),BackColor=hot?C("284942"):C("252b2c"),ForeColor=hot?Mint:Light,
                    AccessibleName=title,Cursor=Cursors.Hand,TabIndex=side.Controls.Count};
                b.FlatAppearance.BorderColor=hot?C("65ab95"):C("434d4d");
                b.Click+=(_,_)=>act();
                Add(side,b,14,y,width,h);y+=h+6;return b;
            }
            int i=tree.Selected;
            if(i>=0){
                var node=Nodes[i];
                int option=Option(f,i);
                Row("back","‹   Passive summary",33,()=>{tree.Focus();InspectNode(-1);});
                y+=8;
                LineOf(Caption(i,option),32,Gold,2);
                int path=System.Numerics.BitOperations.PopCount(PathTo(i)&~f.TreeMask);
                LineOf(path==0?"Allocated"+(option==0?"":$"   ·   Option {option}"):
                    $"Path cost   {path} "+(path==1?"point":"points"),26,path==0?Mint:Sub,3);
                LineOf(Description(i),44,Light);
                y+=6;
                if(pending>=0&&pending!=i)LineOf("Choose this passive first to complete the path.",48,Gold,3);
                if(node.Example>0){
                    LineOf(option==0?"Choose one":"You can change this option at any time.",30,option==0?Gold:Sub,option==0?3:0);
                    for(int j=1;j<=node.Options.Length;j++){
                        int n=j;
                        string title=$"{j}   {node.Options[j-1]}"+(j==option?"   ✓":"");
                        if(node.Id!=379)title+="\n"+Description(i,j);
                        int h=TextRenderer.MeasureText(title,Font,new Size(S(width-23),int.MaxValue),
                            TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
                        var button=Row("choice"+n,title,Math.Max(41,(int)Math.Ceiling(h/scale)+16),()=>Choose(i,n),j==option);
                        button.AccessibleDescription=j==option?"Selected":"Not selected";
                    }
                }else if(path>0)Row("allocate","Allocate path",39,()=>ActivateNode(i,false),true);
                if(path==0){
                    int refund=System.Numerics.BitOperations.PopCount(Descendants(i)&f.TreeMask);
                    Row("remove",$"Remove   ·   refund {refund} "+(refund==1?"point":"points"),39,()=>{tree.Focus();ActivateNode(i,true);});
                }
                y+=10;
            }else{
                LineOf("Passive summary",34,Gold,2);
                LineOf("Choices",35,Sub,3);
                foreach(int index in new[]{5,7,11,17,19,23}){
                    int n=Option(f,index);var node=Nodes[index];
                    Row("node"+index,node.Name+"\n"+(n==0?"Not allocated":n+"   "+node.Options[n-1]),
                        52,()=>{tree.Focus();InspectNode(index);},n>0);
                }
                y+=6;
            }
            LineOf($"Logbook Chance    {f.LogbookNodes}/12    +{5*f.LogbookNodes}%",31,Mint,3);
            LineOf("Expedition Logbooks dropped by Runic Monsters",40,Sub,0);
            if(i<0){
                LineOf("Other passives",26,Gold,3);
                var active=Nodes.Where((n,k)=>n.Radius==22&&Has(f.TreeMask,k)).Select(n=>n.Name).ToArray();
                LineOf(active.Length==0?"None allocated.":string.Join("  ·  ",active),72,Light,0);
            }
            LineOf("Arrows move   ·   Enter selects\nDel removes   ·   Ctrl+Z undoes\nCtrl+S saves   ·   Ctrl+F searches",53,Sub,0);
            side.AutoScrollMinSize=new(0,S(y+9));
        }finally{side.ResumeLayout(true);}
        tree.Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
        if(search.Focused&&key is Keys.Enter or Keys.Down or Keys.Up){
            var all=tree.Matches;
            if(all.Length==0)return true;
            if(key==Keys.Enter){tree.Focus();return true;}
            int index=Array.IndexOf(all,tree.Selected);
            InspectNode(all[(index+all.Length+(key==Keys.Up?-1:1))%all.Length]);
            return true;
        }
        if(key==(Keys.Control|Keys.S)){Save();return true;}
        if(key==(Keys.Control|Keys.Z)&&!search.Focused){Undo();return true;}
        if(key==Keys.Escape&&search.Focused&&search.TextLength>0){search.Clear();tree.Focus();InspectNode(-1);return true;}
        if(key==Keys.Escape&&pending>=0){tree.Focus();InspectNode(-1);return true;}
        if(key is Keys.PageDown or Keys.PageUp){
            side.AutoScrollPosition=new(0,Math.Max(0,-side.AutoScrollPosition.Y+(key==Keys.PageDown?1:-1)*(side.Height-40)));
            return true;
        }
        if(tree.Selected>=0&&!search.Focused&&key>=Keys.D1&&key<=Keys.D6&&(int)key-(int)Keys.D0<=Nodes[tree.Selected].Options.Length){
            Choose(tree.Selected,(int)key-(int)Keys.D0);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
}

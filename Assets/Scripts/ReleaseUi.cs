using System;

namespace EcoPatrol {
    public readonly struct UiBounds {
        public readonly double X, Y, Width, Height;
        public UiBounds(double x, double y, double width, double height) {
            X=x; Y=y; Width=width; Height=height;
        }
    }

    public sealed class ReleaseUi {
        public const string Version = "1.1.0";
        public const string TutorialKey = "tutorial.v1.complete";
        public const double TransitionSeconds = .18;
        public static readonly string[] Titles = { "Двигайтесь по площадке", "Различайте упаковку и батарейки", "Откройте выход" };
        public static readonly string[] Steps = {
            "Нажимайте экранные стрелки. Можно использовать клавиши со стрелками или WASD.",
            "Зелёная упаковка +1 приближает к цели. Батарейка −1 отнимает жизнь и не засчитывается.",
            "Соберите всю упаковку и войдите в выход. При потере трёх жизней нажмите «Повторить»."
        };
        readonly IStorage storage;
        public int Step { get; private set; } = -1;
        public bool About { get; private set; }
        public bool IsModal => Step >= 0 || About;
        public double Opacity { get; private set; } = 1;
        public bool Ready => Opacity >= 1;
        public ReleaseUi(IStorage storage) {
            this.storage=storage;
            if(storage.Read(TutorialKey,0)==0) ShowTutorial();
        }
        public void ShowTutorial() { About=false; Step=0; Enter(); }
        public void ShowAbout() { Step=-1; About=true; Enter(); }
        public void CloseAbout() { About=false; }
        public void Next() {
            if(Step<0 || !Ready) return;
            if(Step==Steps.Length-1) FinishTutorial();
            else { Step++; Enter(); }
        }
        public void FinishTutorial() {
            if(Step<0 || !Ready) return;
            Step=-1;
            storage.Write(TutorialKey,1);
            storage.Flush();
        }
        public void Enter() { Opacity=0; }
        public void Tick(double unscaledDelta) {
            Opacity=Math.Min(1,Opacity+Math.Max(0,unscaledDelta)/TransitionSeconds);
        }
        public static UiBounds Fit(UiBounds safe, bool simulate) {
            double ix=simulate?safe.Width*.08:0, iy=simulate?safe.Height*.05:0;
            double width=safe.Width-2*ix,height=safe.Height-2*iy;
            double scale=Math.Min(width/960,height/540);
            double contentWidth=960*scale,contentHeight=540*scale;
            return new UiBounds(safe.X+ix+(width-contentWidth)/2,safe.Y+iy+(height-contentHeight)/2,contentWidth,contentHeight);
        }
    }
}

using UnityEngine;
using EcoPatrol;

public sealed class PatrolView : MonoBehaviour {
    sealed class Preferences : IStorage {
        public int Read(string key, int fallback) => PlayerPrefs.GetInt("eco.pm12." + key, fallback);
        public void Write(string key, int value) => PlayerPrefs.SetInt("eco.pm12." + key, value);
        public void Flush() => PlayerPrefs.Save();
    }
    static readonly Color Ink = new Color32(17, 39, 39, 255);
    static readonly Color Panel = new Color32(35, 75, 67, 255);
    static readonly Color Mint = new Color32(133, 225, 160, 255);
    static readonly Color Gold = new Color32(248, 179, 106, 255);
    static readonly Color Paper = new Color32(244, 249, 242, 255);
    [SerializeField] bool simulateInsets;
    Patrol game;
    ReleaseUi release;
    Phase previous;
    bool pausedTime;
    public void CaptureFrame() {
        string directory = System.IO.Path.Combine(Application.persistentDataPath, "ReleaseFrames");
        System.IO.Directory.CreateDirectory(directory);
        string file = System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png";
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(directory, file));
    }
    Texture2D white;
    AudioSource audioOut;
    AudioClip good, bad;
    GUIStyle text, heading, centered, button, small;
    float nextMove;

    void Awake() {
        var storage = new Preferences();
        game = new Patrol(storage);
        release = new ReleaseUi(storage);
        previous = game.State;
        white = Texture2D.whiteTexture;
        audioOut = gameObject.AddComponent<AudioSource>();
        audioOut.playOnAwake = false;
        good = Tone("Упаковка", 620);
        bad = Tone("Батарейка", 180);
        audioOut.volume = game.Volume / 100f;
    }
    AudioClip Tone(string title, float frequency) {
        const int rate = 22050;
        float[] samples = new float[2205];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = Mathf.Sin(2 * Mathf.PI * frequency * i / rate) * (1f - (float)i / samples.Length) * .22f;
        AudioClip clip = AudioClip.Create(title, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
    void OnDestroy() {
        if (pausedTime) Time.timeScale = 1;
        if (good != null) Destroy(good);
        if (bad != null) Destroy(bad);
    }
    void OnApplicationFocus(bool hasFocus) { if (game != null) game.Focus(hasFocus); }
    void OnApplicationPause(bool paused) { if (game != null && paused) game.Focus(false); }
    void Update() {
        if (previous != game.State) {
            previous = game.State;
            if (previous == Phase.Paused || previous == Phase.Won || previous == Phase.Lost) release.Enter();
        }
        bool shouldPause = game.State == Phase.Paused;
        if (pausedTime != shouldPause) {
            pausedTime = shouldPause;
            Time.timeScale = pausedTime ? 0 : 1;
        }
        release.Tick(Time.unscaledDeltaTime);
        game.Tick(Time.unscaledDeltaTime);
        if (Input.GetKeyDown(KeyCode.F9)) CaptureFrame();
        if (release.IsModal) return;
        if (Input.GetKeyDown(KeyCode.Escape)) {
            if (game.State == Phase.Playing) game.Pause();
            else if (game.State == Phase.Paused && release.Ready) game.Resume();
        }
        if (game.State != Phase.Playing || Time.unscaledTime < nextMove) return;
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) Move(0,-1);
        else if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) Move(0,1);
        else if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) Move(-1,0);
        else if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) Move(1,0);
    }
    void Move(int dx,int dy) {
        int points=game.Points, lives=game.Lives;
        game.Move(dx,dy);
        nextMove = Time.unscaledTime + .12f;
        if (game.Points > points) audioOut.PlayOneShot(good);
        if (game.Lives < lives) audioOut.PlayOneShot(bad);
    }
    void Styles() {
        if (text != null) return;
        text = new GUIStyle(GUI.skin.label) { fontSize=20, wordWrap=true };
        text.normal.textColor=Paper;
        small = new GUIStyle(text) { fontSize=17 };
        heading = new GUIStyle(text) { fontSize=38, fontStyle=FontStyle.Bold };
        centered = new GUIStyle(text) { alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold };
        button = new GUIStyle(GUI.skin.button) { fontSize=20, fontStyle=FontStyle.Bold };
    }
    void Box(Rect r, Color color) {
        Color old=GUI.color; color.a*=old.a; GUI.color=color; GUI.DrawTexture(r,white); GUI.color=old;
    }
    void Label(float x,float y,float w,float h,string value,GUIStyle style) => GUI.Label(new Rect(x,y,w,h),value,style);
    bool Button(float x,float y,float w,float h,string label) => GUI.Button(new Rect(x,y,w,h),label,button);
    void OnGUI() {
        Styles();
        Rect safe = Screen.safeArea;
        UiBounds fit = ReleaseUi.Fit(new UiBounds(safe.x,Screen.height-safe.yMax,safe.width,safe.height),simulateInsets);
        float scale=(float)fit.Width/960;
        GUI.matrix = Matrix4x4.TRS(new Vector3((float)fit.X,(float)fit.Y,0),Quaternion.identity,new Vector3(scale,scale,1));
        Box(new Rect(0,0,960,540),Ink);
        Label(30,18,900,60,"Экологический патруль",heading);
        if (release.IsModal) {
            Modal();
            return;
        }
        if (game.State == Phase.Menu) {
            Label(30,100,800,65,"Соберите зелёную упаковку и доберитесь до выхода. Батарейки отнимают жизни.",text);
            if(Button(30,205,340,56,"Выбрать уровень")) game.Select();
            if(Button(30,275,340,56,"Настройки")) game.Settings();
            if(Button(395,205,340,56,"Как играть")) release.ShowTutorial();
            if(Button(395,275,340,56,"Об игре")) release.ShowAbout();
            Label(30,390,880,58,"Управление: стрелки, WASD или экранные кнопки.",small);
            return;
        }
        if (game.State == Phase.Levels) {
            for(int i=0;i<Patrol.Levels.Length;i++) {
                var old=GUI.enabled; GUI.enabled=i<=game.OpenLevel;
                if(Button(30,115+i*74,560,56,(i+1)+"  "+Patrol.Levels[i].Name+(GUI.enabled?"":"  ·  Закрыт"))) game.Start(i);
                GUI.enabled=old;
                if(game.Record(i)>=0) Label(610,115+i*74,250,56,"Рекорд сохранён",small);
            }
            if(Button(30,365,180,48,"В меню")) game.Menu();
            return;
        }
        if (game.State == Phase.Settings) {
            Label(30,116,450,42,"Громкость: "+game.Volume+"%",text);
            int volume=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(30,180,410,40),game.Volume,0,100));
            if(volume!=game.Volume) { game.SetVolume(volume); audioOut.volume=volume/100f; }
            if(Button(30,255,190,48,"В меню")) game.Menu();
            return;
        }
        Field();
        if(game.State != Phase.Playing) Overlay();
    }
    void Modal() {
        Color old=GUI.color;
        bool enabled=GUI.enabled;
        GUI.color=new Color(old.r,old.g,old.b,(float)release.Opacity);
        GUI.enabled=enabled && release.Ready;
        Box(new Rect(30,112,900,352),Panel);
        if (release.About) {
            Label(56,136,850,60,"Об игре",heading);
            Label(56,212,850,116,"Версия "+ReleaseUi.Version+" • Вариант 01\nПроект практики: Павел Гагарин.\nГрафика игрового поля построена программно. Звуки синтезированы.",text);
            if(Button(56,360,240,52,"В меню")) release.CloseAbout();
        } else {
            int step=release.Step;
            Label(56,137,860,56,(step+1)+"/3  "+ReleaseUi.Titles[step],heading);
            Label(56,228,840,92,ReleaseUi.Steps[step],text);
            if(Button(56,360,240,52,"Пропустить")) release.FinishTutorial();
            if(Button(642,360,240,52,step==2?"К меню":"Далее")) release.Next();
        }
        GUI.color=old; GUI.enabled=enabled;
    }
    void Field() {
        Label(30,82,800,42,(game.Current+1)+"  "+game.Active.Name+"   Упаковка: "+game.Points+"/"+game.Active.Goal+"   Жизни: "+game.Lives+"   "+(int)game.Elapsed+" с",text);
        for(int y=0;y<game.Active.Height;y++) for(int x=0;x<game.Active.Width;x++) {
            Rect cell=new Rect(30+x*48,140+y*46,44,42);
            char id=game.Tile(x,y);
            Box(cell,id=='#'?Panel:new Color32(27,58,54,255));
            if(id=='G'||id=='B'||id=='E') {
                Box(new Rect(cell.x+3,cell.y+3,38,36),id=='G'?new Color32(39,112,68,255):id=='B'?new Color32(118,62,38,255):Panel);
                GUI.Label(cell,id=='G'?"+1":id=='B'?"−1":game.Points==game.Active.Goal?"→":"×",centered);
            }
            if(x==game.X && y==game.Y) {
                Box(new Rect(cell.x+4,cell.y+4,36,34),Mint);
                Label(cell.x+9,cell.y+6,30,30,"◆",small);
            }
        }
        Label(690,206,240,45,"+1 упаковка  /  −1 батарейка",small);
        if(game.State==Phase.Playing) {
            if(Button(752,255,56,48,"↑")) Move(0,-1);
            if(Button(690,309,56,48,"←")) Move(-1,0);
            if(Button(752,309,56,48,"↓")) Move(0,1);
            if(Button(814,309,56,48,"→")) Move(1,0);
            if(Button(695,150,180,48,"Пауза")) game.Pause();
        }
        Label(30,510,900,28,game.Notice,small);
    }
    void Overlay() {
        Color old=GUI.color;
        bool enabled=GUI.enabled;
        GUI.color=new Color(old.r,old.g,old.b,(float)release.Opacity);
        GUI.enabled=enabled && release.Ready;
        Box(new Rect(228,176,504,264),Panel);
        string title=game.State==Phase.Paused?"Пауза":game.State==Phase.Won?"Победа":"Поражение";
        Label(254,193,450,55,title,heading);
        string detail=game.State==Phase.Paused?"Попытка остановлена.":game.Notice;
        Label(254,250,452,46,detail,text);
        if(game.State==Phase.Paused && Button(254,317,210,48,"Продолжить")) game.Resume();
        if(game.State==Phase.Won && game.Current<Patrol.Levels.Length-1 && Button(254,317,210,48,"Дальше")) game.Next();
        if(game.State!=Phase.Playing && Button(487,317,210,48,"Повторить")) game.Restart();
        if(game.State!=Phase.Playing && Button(254,378,210,48,"В меню")) game.Menu();
        GUI.color=old; GUI.enabled=enabled;
    }
}

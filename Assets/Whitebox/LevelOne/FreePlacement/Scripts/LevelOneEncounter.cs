using System.Collections.Generic;
using UnityEngine;

namespace QiQiGame.Whitebox
{
    [DisallowMultipleComponent, RequireComponent(typeof(FreePlacementPreview))]
    public sealed class LevelOneEncounter : MonoBehaviour
    {
        public enum Phase { Setup, Defend, Won, Lost }

        [SerializeField] private Transform shell, coral, hammer, apprentice;
        [SerializeField] private GameObject corePrefab;
        [SerializeField] private Material pearl, jade, rose, ink;

        private const int WaveSize = 12, MaxCoreHealth = 10, MaxTowerHealth = 6;
        private readonly List<DemoButterfly> moths = new List<DemoButterfly>(WaveSize);
        private readonly int[] towerHealth = new int[3];
        private Transform[] towers;
        private Transform core;
        private FreePlacementPreview layout;
        private DemoTowerActions actions;
        private DemoApprenticeMotion walker;
        private float spawnTimer, pushCooldown;
        private bool placingCore = true;
        private Font hudFont;
        private GUIStyle hudStyle;
        public Phase State { get; private set; }
        public int CoreHealth { get; private set; }
        public int Spawned { get; private set; }
        public int Defeated { get; private set; }

        private void Awake()
        {
            layout = GetComponent<FreePlacementPreview>();
            towers = new[]{shell, coral, hammer};
            walker = gameObject.AddComponent<DemoApprenticeMotion>();
            walker.Configure(apprentice, layout.SceneCamera, layout);
            actions = gameObject.AddComponent<DemoTowerActions>();
            actions.Configure(shell, coral, hammer, pearl, jade, rose);
            ResetEncounter();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) { ResetEncounter(); return; }
            if (State == Phase.Setup)
            {
                if (Input.GetKeyDown(KeyCode.C)) placingCore = true;
                if (placingCore && Input.GetMouseButtonDown(0) &&
                    layout.TryGetEmptyGround(Input.mousePosition, out var point)) TryPlaceCore(point);
                if (Input.GetKeyDown(KeyCode.Space)) BeginDefense();
            }
            if (State == Phase.Setup || State == Phase.Defend)
            {
                var input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                walker.Move(input, Time.deltaTime);
            }
            if (State == Phase.Defend && Input.GetKeyDown(KeyCode.E)) PushNearby();
            Step(Time.deltaTime);
        }

        public bool TryPlaceCore(Vector3 position)
        {
            if (State != Phase.Setup || !layout.PlayArea.Contains(new Vector2(position.x, position.z))) return false;
            if (!core) core = Instantiate(corePrefab, transform).transform;
            core.position = new Vector3(position.x, 0, position.z);
            placingCore = false;
            return true;
        }

        public bool BeginDefense()
        {
            if (State != Phase.Setup || !core) return false;
            State = Phase.Defend; layout.DragEnabled = false; placingCore = false; spawnTimer = 0;
            return true;
        }

        public void ResetEncounter()
        {
            actions.Clear();
            foreach (var moth in moths) if (moth) { moth.gameObject.SetActive(false); Destroy(moth.gameObject); }
            moths.Clear(); walker.ResetPose();
            for (int i=0; i<towers.Length; i++)
            { towerHealth[i]=MaxTowerHealth; towers[i].gameObject.SetActive(true); }
            CoreHealth=MaxCoreHealth; Spawned=0; Defeated=0; pushCooldown=0;
            layout.DragEnabled = true; placingCore = !core; State=Phase.Setup;
        }

        public void Step(float dt)
        {
            if (State!=Phase.Defend || dt<=0) return;
            pushCooldown=Mathf.Max(0,pushCooldown-dt);
            spawnTimer-=dt;
            if (Spawned<WaveSize && spawnTimer<=0)
            {
                ++Spawned; spawnTimer=1.15f;
                var enemyObject = new GameObject("素蝶 "+Spawned);
                enemyObject.transform.SetParent(transform,false);
                enemyObject.transform.position=new Vector3(8.15f,0,Random.Range(-6.55f,6.55f));
                var enemy=enemyObject.AddComponent<DemoButterfly>();
                enemy.Initialize(core,towers,5,1.35f,rose,ink,OnDefeated,OnStrike);
                moths.Add(enemy);
            }
            for (int i=0; i<moths.Count && State==Phase.Defend; i++)
                if (moths[i].Alive) moths[i].Tick(dt);
            if (State!=Phase.Defend) return;
            actions.Tick(dt,moths,core.position);
            for (int i=moths.Count-1; i>=0; --i)
                if (!moths[i].Alive) moths.RemoveAt(i);
            if (Spawned==WaveSize && moths.Count==0) Finish(Phase.Won);
        }

        private void OnDefeated(DemoButterfly moth)
        {
            ++Defeated; moth.gameObject.SetActive(false); Destroy(moth.gameObject);
        }

        private void OnStrike(Transform target,int damage)
        {
            if (State!=Phase.Defend || damage<=0) return;
            if (target==core)
            {
                CoreHealth=Mathf.Max(0,CoreHealth-damage);
                if (CoreHealth==0) Finish(Phase.Lost);
                return;
            }
            int i=System.Array.IndexOf(towers,target);
            if (i<0 || !target.gameObject.activeSelf) return;
            towerHealth[i]=Mathf.Max(0,towerHealth[i]-damage);
            if (towerHealth[i]==0) target.gameObject.SetActive(false);
        }

        private void PushNearby()
        {
            if(pushCooldown>0) return;
            pushCooldown=.8f;
            foreach (var moth in moths)
            {
                if (!moth.Alive) continue;
                Vector3 delta=moth.transform.position-apprentice.position; delta.y=0;
                if (delta.sqrMagnitude>2.15f*2.15f) continue;
                Vector3 direction=delta.sqrMagnitude<.0001f ? Vector3.right : delta.normalized;
                moth.Interrupt(.45f);
                var next=moth.transform.position+direction*.95f;
                var area=layout.PlayArea;
                next.x=Mathf.Clamp(next.x,area.xMin,8.15f);next.z=Mathf.Clamp(next.z,area.yMin,area.yMax);
                moth.transform.position=next;
            }
        }

        private void Finish(Phase outcome)
        { State=outcome; actions.Clear(); walker.ResetPose(); }

        private void OnGUI()
        {
            if (Event.current.type!=EventType.Repaint) return;
            if (hudStyle==null)
            {
                hudFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Noto Sans CJK SC","Arial"},18);
                hudStyle=new GUIStyle(GUI.skin.label){font=hudFont,fontSize=16,alignment=TextAnchor.MiddleCenter};
                hudStyle.normal.textColor=new Color(.96f,.94f,.91f);
            }
            string message;
            switch(State)
            {
                case Phase.Setup:
                    message=placingCore ? "点击空地放置修复核   ·   WASD 移动   ·   F3 网格" :
                        "空格 开始防守   ·   拖动试摆   ·   C 重选核心   ·   WASD 移动   ·   F3 网格";
                    break;
                case Phase.Defend:
                    message=$"修复核 {CoreHealth}/{MaxCoreHealth}    击退 {Defeated}/{WaveSize}    ·    WASD 移动    E 推挡    R 重布";
                    break;
                case Phase.Won: message="守住了修复核    ·    R 重新布防";break;
                default: message="修复核失守    ·    R 重新布防";break;
            }
            float scale=Mathf.Clamp(Screen.width/1200f,.7f,1.3f);hudStyle.fontSize=Mathf.RoundToInt(15*scale);
            var content=new GUIContent(message);var size=hudStyle.CalcSize(content);
            var bounds=new Rect((Screen.width-size.x-32)/2,Screen.height-48*scale,size.x+32,34*scale);
            Color original=GUI.color;GUI.color=new Color(.08f,.07f,.09f,.88f);
            GUI.DrawTexture(bounds,Texture2D.whiteTexture);GUI.color=original;GUI.Label(bounds,content,hudStyle);
        }

        private void OnDestroy(){if(hudFont) Destroy(hudFont);}
    }
}

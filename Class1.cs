using GlobalEnums;
using HKMirror.Hooks.ILHooks;
using HKMirror.Hooks.OnHooks;
using HKMirror.Reflection;
using HKMirror.Reflection.InstanceClasses;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using IL;
using IL.tk2dRuntime.TileMap;
using JetBrains.Annotations;
using Modding;
using On;
using Satchel.Reflected;
using Steamworks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Timers;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.SocialPlatforms;
using UnityEngine.UIElements;
using UnityStandardAssets.ImageEffects;
using Vasi;
using static Mono.Security.X509.X520;
using static UnityEngine.ParticleSystem;
using static UnityEngine.Rendering.VirtualTexturing.Debugging;
using static Zenymbra.HKlearn;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;  
using Random = UnityEngine.Random;  

namespace Zenymbra
{
    [Serializable]
    public class BloodShadowBossSettings
    {
        public bool Enabled = true;
    }

    public class HKlearn : Mod, IMenuMod
    {
        public static GameObject Boss;
        public static GameObject Boss2;
        public static GameObject Hero;
        public static GameObject Chain;
        public GameObject PlatPrefab;
        public  static GameObject Blast1;
        public int p1 = 0;
        public int p2 = 0;
        public int p3 = 0;
        internal static HKlearn Instance;
        internal static BloodShadowBossSettings Settings = new BloodShadowBossSettings();

        public override string GetVersion() => "1.5";

        public HKlearn() : base("极影")
        {
            Instance = this;
            LoadSettings();
        }
        public static GameObject CallTitle;
        private static GameObject _titleGo;
        public static GameObject SpiralFireBall;
        public static GameObject NailPrefab;
        public static GameObject Lineprefab;
        public static GameObject Glow;
        public static GameObject Dash_effect;
        private static string SettingsPath
        {
            get
            {
                string dir = Path.GetDirectoryName(typeof(HKlearn).Assembly.Location);
                return dir == null ? null : Path.Combine(dir, "Settings.json");
            }
        }

        private static void LoadSettings()
        {
            try
            {
                string path = SettingsPath;
                if (path != null && File.Exists(path))
                {
                    Settings = Newtonsoft.Json.JsonConvert.DeserializeObject<BloodShadowBossSettings>(File.ReadAllText(path))
                        ?? new BloodShadowBossSettings();
                }
            }
            catch (Exception ex)
            {
                Instance.LogError("Settings load failed: " + ex.Message);
                Settings = new BloodShadowBossSettings();
            }
        }

        private static void SaveSettings()
        {
            try
            {
                string path = SettingsPath;
                if (path == null) return;
                string dir = Path.GetDirectoryName(path);
                if (dir != null && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(Settings, Newtonsoft.Json.Formatting.Indented));
            }
            catch (Exception ex)
            {
                Instance.LogError("Settings save failed: " + ex.Message);
            }
        }

        public bool ToggleButtonInsideMenu => true;

        public List<IMenuMod.MenuEntry> GetMenuData(IMenuMod.MenuEntry? menu)
        {
            return new List<IMenuMod.MenuEntry>
            {
                new IMenuMod.MenuEntry(
                    "启用该mod",
                    new[] { "Off", "On" },
                    "",
                    value => { Settings.Enabled = value == 1; SaveSettings(); },
                    () => Settings.Enabled ? 1 : 0)
            };
        }

        public override void Initialize(Dictionary<string, Dictionary<string, GameObject>> preloadedObjects)
        {
            On.HeroController.CheckNearRoof += CheckNearRoof;
            On.HeroController.CheckTouchingGround += CheckTouchingGround;
            On.HeroController.CheckTouching += CheckTouching;
            On.HeroController.CheckTouchingAdvanced += CheckTouchingAdvanced;
            On.PlayMakerFSM.Start += PlayMakerFsM_Start;
            ModHooks.LanguageGetHook += ModHooks_LanguageGetHook_Workshop;
            BgmLoader.Load();
            TitleHelper.Prepare(preloadedObjects["GG_Radiance"]["Boss Control"].gameObject);
            //TitleHelper.HookMusic();
            //TitleHelper.StartWatchdog();
            if (!Settings.Enabled) return;
            try
            {
                var grimm = preloadedObjects["GG_Grimm_Nightmare"]["Grimm Control/Nightmare Grimm Boss"].gameObject;
                SpiralFireBall = grimm.LocateMyFSM("Control").GetState("Fire Low R").GetAction<SpawnObjectFromGlobalPool>().gameObject.Value;
                //var fsm = SpiralFireBall.LocateMyFSM("Control");
                //fsm.GetAction<Collision2dEventLayer>("Fire", 3).sendEvent = null;
                //fsm.GetState("Fire").RemoveAction(3);
                SpiralFireBall.layer = LayerMask.NameToLayer("Attack");

                var plat = preloadedObjects["GG_Ghost_Xero_V"]["gg_plat_float_wider"].gameObject;
            }
            catch (Exception e)
            {
                LogError("极影 Initialize 失败: " + e);
            }
        }
        public static string ModHooks_LanguageGetHook_Workshop(string key, string sheet, string text)
        {
            if (key == "NAME_HK_PRIME" && sheet == "CP3")
            {
                if (Language.Language.CurrentLanguage() == Language.LanguageCode.ZH)
                {
                    text = "极影";
                }
                else
                {
                    text = "Zenymbra";
                }
            }
            if (key == "GG_S_HK" && sheet == "CP3")
            {
                if (Language.Language.CurrentLanguage() == Language.LanguageCode.ZH)
                {
                    text = "登峰之剑";
                }
                else
                {
                    text = "The peak of swordmaster";
                }
            }
            if (key == "ABSOLUTE_RADIANCE_MAIN")
            {
                if (Language.Language.CurrentLanguage() == Language.LanguageCode.ZH)
                {
                    text = "极影";
                }
                else
                {
                    text = "Zenymbra";
                }
            }
            return text;
        }
        private bool CheckNearRoof(On.HeroController.orig_CheckNearRoof orig, HeroController self)
        {
            // 倒立判定：不能加新字段，就看骑士自己身上的两个特征
            Rigidbody2D rb = self.GetComponent<Rigidbody2D>();
            bool upsideDown = self.transform.localScale.y < 0f || (rb != null && rb.gravityScale < 0f);
            if (!Settings.Enabled || !upsideDown) return orig(self);   // 正立：原版

            Collider2D col2d = Mirror.GetField<HeroController, Collider2D>(self, "col2d");
            if (col2d == null) return orig(self);

            Vector2 origin = new Vector2(col2d.bounds.max.x, col2d.bounds.min.y);
            Vector2 origin2 = col2d.bounds.min;
            Vector2 origin3 = new Vector2(col2d.bounds.center.x + col2d.bounds.size.x / 4f, col2d.bounds.min.y);
            Vector2 origin4 = new Vector2(col2d.bounds.center.x - col2d.bounds.size.x / 4f, col2d.bounds.min.y);
            Vector2 direction = new Vector2(-0.5f, -1f);
            Vector2 direction2 = new Vector2(0.5f, -1f);
            Vector2 down = Vector2.down;
            RaycastHit2D raycastHit2D = Physics2D.Raycast(origin2, direction, 2f, 256);
            RaycastHit2D raycastHit2D2 = Physics2D.Raycast(origin, direction2, 2f, 256);
            RaycastHit2D raycastHit2D3 = Physics2D.Raycast(origin3, down, 1f, 256);
            RaycastHit2D raycastHit2D4 = Physics2D.Raycast(origin4, down, 1f, 256);
            return raycastHit2D.collider != null || raycastHit2D2.collider != null || raycastHit2D3.collider != null || raycastHit2D4.collider != null;
        }

        private bool CheckTouchingGround(On.HeroController.orig_CheckTouchingGround orig, HeroController self)
        {
            Rigidbody2D rb = self.GetComponent<Rigidbody2D>();
            bool upsideDown = self.transform.localScale.y < 0f || (rb != null && rb.gravityScale < 0f);
            if (!Settings.Enabled || !upsideDown) return orig(self);   // ★ 正立：原版向下找地

            Collider2D col2d = Mirror.GetField<HeroController, Collider2D>(self, "col2d");
            if (col2d == null) return orig(self);

            Vector2 vector = new Vector2(col2d.bounds.min.x, col2d.bounds.center.y);
            Vector2 vector2 = col2d.bounds.center;
            Vector2 vector3 = new Vector2(col2d.bounds.max.x, col2d.bounds.center.y);
            float distance = col2d.bounds.extents.y + 0.16f;

            RaycastHit2D raycastHit2D = Physics2D.Raycast(vector, Vector2.up, distance, 256);
            RaycastHit2D raycastHit2D2 = Physics2D.Raycast(vector2, Vector2.up, distance, 256);
            RaycastHit2D raycastHit2D3 = Physics2D.Raycast(vector3, Vector2.up, distance, 256);
            return raycastHit2D.collider != null || raycastHit2D2.collider != null || raycastHit2D3.collider != null;
        }

        private List<CollisionSide> CheckTouching(On.HeroController.orig_CheckTouching orig, HeroController self, PhysLayers layer)
        {
            Rigidbody2D rb = self.GetComponent<Rigidbody2D>();
            bool upsideDown = self.transform.localScale.y < 0f || (rb != null && rb.gravityScale < 0f);
            if (!Settings.Enabled || !upsideDown) return orig(self, layer);   // ★

            Collider2D col2d = Mirror.GetField<HeroController, Collider2D>(self, "col2d");
            if (col2d == null) return orig(self, layer);

            List<CollisionSide> list = new List<CollisionSide>(4);
            Vector3 center = col2d.bounds.center;
            float distance = col2d.bounds.extents.x + 0.16f;
            float distance2 = col2d.bounds.extents.y + 0.16f;
            int mask = 1 << (int)layer;
            RaycastHit2D raycastHit2D = Physics2D.Raycast(center, Vector2.down, distance2, mask);
            RaycastHit2D raycastHit2D2 = Physics2D.Raycast(center, Vector2.right, distance, mask);
            RaycastHit2D raycastHit2D3 = Physics2D.Raycast(center, Vector2.up, distance2, mask);
            RaycastHit2D raycastHit2D4 = Physics2D.Raycast(center, Vector2.left, distance, mask);
            if (raycastHit2D.collider != null) list.Add(CollisionSide.top);
            if (raycastHit2D2.collider != null) list.Add(CollisionSide.right);
            if (raycastHit2D3.collider != null) list.Add(CollisionSide.bottom);
            if (raycastHit2D4.collider != null) list.Add(CollisionSide.left);
            return list;
        }

        private List<CollisionSide> CheckTouchingAdvanced(On.HeroController.orig_CheckTouchingAdvanced orig, HeroController self, PhysLayers layer)
        {
            Rigidbody2D rb = self.GetComponent<Rigidbody2D>();
            bool upsideDown = self.transform.localScale.y < 0f || (rb != null && rb.gravityScale < 0f);
            if (!Settings.Enabled || !upsideDown) return orig(self, layer);   // ★

            Collider2D col2d = Mirror.GetField<HeroController, Collider2D>(self, "col2d");
            if (col2d == null) return orig(self, layer);

            List<CollisionSide> list = new List<CollisionSide>();
            Vector2 origin = new Vector2(col2d.bounds.min.x, col2d.bounds.max.y);
            Vector2 origin2 = new Vector2(col2d.bounds.center.x, col2d.bounds.max.y);
            Vector2 origin3 = new Vector2(col2d.bounds.max.x, col2d.bounds.max.y);
            Vector2 origin4 = new Vector2(col2d.bounds.min.x, col2d.bounds.center.y);
            Vector2 origin5 = new Vector2(col2d.bounds.max.x, col2d.bounds.center.y);
            Vector2 origin6 = new Vector2(col2d.bounds.min.x, col2d.bounds.min.y);
            Vector2 origin7 = new Vector2(col2d.bounds.center.x, col2d.bounds.min.y);
            Vector2 origin8 = new Vector2(col2d.bounds.max.x, col2d.bounds.min.y);
            int mask = 1 << (int)layer;
            RaycastHit2D raycastHit2D = Physics2D.Raycast(origin, Vector2.up, 0.16f, mask);
            RaycastHit2D raycastHit2D2 = Physics2D.Raycast(origin2, Vector2.up, 0.16f, mask);
            RaycastHit2D raycastHit2D3 = Physics2D.Raycast(origin3, Vector2.up, 0.16f, mask);
            RaycastHit2D raycastHit2D4 = Physics2D.Raycast(origin3, Vector2.right, 0.16f, mask);
            RaycastHit2D raycastHit2D5 = Physics2D.Raycast(origin5, Vector2.right, 0.16f, mask);
            RaycastHit2D raycastHit2D6 = Physics2D.Raycast(origin8, Vector2.right, 0.16f, mask);
            RaycastHit2D raycastHit2D7 = Physics2D.Raycast(origin8, Vector2.down, 0.16f, mask);
            RaycastHit2D raycastHit2D8 = Physics2D.Raycast(origin7, Vector2.down, 0.16f, mask);
            RaycastHit2D raycastHit2D9 = Physics2D.Raycast(origin6, Vector2.down, 0.16f, mask);
            RaycastHit2D raycastHit2D10 = Physics2D.Raycast(origin6, Vector2.left, 0.16f, mask);
            RaycastHit2D raycastHit2D11 = Physics2D.Raycast(origin4, Vector2.left, 0.16f, mask);
            RaycastHit2D raycastHit2D12 = Physics2D.Raycast(origin, Vector2.left, 0.16f, mask);
            if (raycastHit2D7.collider != null || raycastHit2D8.collider != null || raycastHit2D9.collider != null)
                list.Add(CollisionSide.top);
            if (raycastHit2D4.collider != null || raycastHit2D5.collider != null || raycastHit2D6.collider != null)
                list.Add(CollisionSide.right);
            if (raycastHit2D.collider != null || raycastHit2D2.collider != null || raycastHit2D3.collider != null)
                list.Add(CollisionSide.bottom);
            if (raycastHit2D10.collider != null || raycastHit2D11.collider != null || raycastHit2D12.collider != null)
                list.Add(CollisionSide.left);
            return list;
        }
        public override List<(string, string)> GetPreloadNames()
        {
            return new List<(string, string)> {
            ("GG_Grimm_Nightmare", "Grimm Control/Nightmare Grimm Boss"),
            ("GG_Ghost_Xero_V","gg_plat_float_wider"),
            ("GG_Workshop","GG_Statue_Radiance/Spotlight/Glow Response statue_beam/light_beam_particles 3"),
            ("GG_Radiance","Boss Control"),
            ("GG_Radiance","Boss Control/White Fader"),
            ("GG_Radiance","Boss Control/Boss Title"),
            };
        }
        public class SpiralFireBallShoot : MonoBehaviour
        {

            public void firefirefire(int n, Vector3 ap, Vector3 bp)
            {
                bp = Hero.transform.position;
                StartCoroutine(ReapeatTimes(1));
                IEnumerator ReapeatTimes(int times)
                {
                    for (int i = 0; i < times; i++)
                    {
                        FireballShoot(n, ap,bp);
                        yield return new WaitForSeconds(0.1f);
                    }
                }
            }
            public void FireballShoot(int n, Vector3 ap, Vector3 bp)
            {
                var SF = Instantiate(SpiralFireBall, bp, Quaternion.Euler(0, 0, 0));
                SF.SetActive(true);
                SF.layer = LayerMask.NameToLayer("Attack");
                SF.AddComponent<FireBallColorControl>();
                SF.AddComponent<FireballHitRecycle1>();
                SF.AddComponent<FireballHitRecycle2>();
                SF.AddComponent<SpriteFlash>();
                if(SF.GetComponent<Rigidbody2D>()==null)
                {
                    SF.AddComponent<Rigidbody2D>();
                }
                var damage = SF.GetComponent<DamageHero>();
                damage.damageDealt = 0;

                if (SF.GetComponent<DamageEnemies>() == null)
                {
                    SF.AddComponent<DamageEnemies>();
                }
                var damage1 = SF.GetComponent<DamageEnemies>();
                damage1.damageDealt = 25;


                Vector2 direction = ap.normalized;
                Vector2 vec = direction * 5;
                SF.GetComponent<Rigidbody2D>().velocity = vec;
                SF.AddComponent<FireBallControl>();
                //float Delaytime = (deltaposition.magnitude / vec.magnitude);
                float Delaytime = 0.8f;
                StartCoroutine(DelayedAction(Delaytime, n, SF));
                IEnumerator DelayedAction(float delaytime, int n1, GameObject SF1)
                {
                    yield return new WaitForSeconds(delaytime);
                    MyMethod(n1, SF1);
                }
            }
            void MyMethod(int n, GameObject SF)
            {
                //SF.GetComponent<FireBallControl>().Spiral(n);
                SF.GetComponent<FireBallControl>().Go();
            }
        }
        public class FireBallColorControl : MonoBehaviour
        {
            public void Update()
            {
                gameObject.GetComponent<tk2dSprite>().color = new Color(0f, 1f, 1f, 1);
                gameObject.transform.Find("Flame_smoke").gameObject.GetComponent<ParticleSystemRenderer>().enabled = false;
                gameObject.transform.Find("lava_particles_03").gameObject.GetComponent<ParticleSystemRenderer>().enabled = false;
            }
        }
        public class FireBallControl : MonoBehaviour
        {
            /*public void Spiral(int n)
            {
                StartCoroutine(ReapeatTimes(3000));
                IEnumerator ReapeatTimes(int times)
                {
                    float t = 0;
                    for (int i = 0; i < times; i++)
                    {
                        LoopMethod(n, t);
                        t += 0.3f;
                        yield return new WaitForSeconds(0.02f);
                    }
                }

                void LoopMethod(int N, float t)
                {
                    gameObject.GetComponent<Rigidbody2D>().velocity = new Vector2(3f * t * Mathf.Cos(t * 0.2f + N * 72 * Mathf.PI / 180), -3f * t * Mathf.Sin(t * 0.2f + N * 72 * Mathf.PI / 180));
                }
            }*/
            public void Go()
            {
                StartCoroutine(ReapeatTimes(3000));
                IEnumerator ReapeatTimes(int times)
                {
                    for (int i = 0; i < times; i++)
                    {
                        Vector2 direction = (Boss.transform.position - gameObject.transform.position).normalized;
                        gameObject.GetComponent<Rigidbody2D>().velocity = direction*(Mathf.Min(i,20)+1);
                        yield return new WaitForSeconds(0.02f);
                    }
                }
            }
        }
        public class FireballHitRecycle1 : MonoBehaviour
        {
            public float destroyDelay = 0.02f;   // 让伤害/特效播完再销毁

            private bool _hit;

            void OnTriggerEnter2D(Collider2D other)
            {
                if (_hit) return;

                HealthManager hm = other.GetComponent<HealthManager>();
                if (hm == null) hm = other.GetComponentInParent<HealthManager>();
                if (hm == null) return;

                if (Boss == null) return;
                if (hm.transform != Boss.transform && !hm.transform.IsChildOf(Boss.transform)) return;

                _hit = true;
                StartCoroutine(RecycleLater());
            }

            private IEnumerator RecycleLater()
            {
                yield return null;                                // 等同帧的 DamageEnemies 结算完
                if (destroyDelay > 0f) yield return new WaitForSeconds(destroyDelay);
                Destroy(gameObject);
            }
        }
        public class FireballHitRecycle2 : MonoBehaviour
        {
            public float destroyDelay = 0.02f;   // 让伤害/特效播完再销毁

            private bool _hit;

            void OnTriggerEnter2D(Collider2D other)
            {
                if (_hit) return;

                HealthManager hm = other.GetComponent<HealthManager>();
                if (hm == null) hm = other.GetComponentInParent<HealthManager>();
                if (hm == null) return;

                if (Boss2 == null) return;
                if (hm.transform != Boss2.transform && !hm.transform.IsChildOf(Boss2.transform)) return;

                _hit = true;
                StartCoroutine(RecycleLater());
            }

            private IEnumerator RecycleLater()
            {
                yield return null;                                // 等同帧的 DamageEnemies 结算完
                if (destroyDelay > 0f) yield return new WaitForSeconds(destroyDelay);
                Destroy(gameObject);
            }
        }

        public class bloodkillerfromsky : MonoBehaviour
        {
            float t = 0;
            public void Update()
            {
                t += Time.deltaTime;
                if (t > 30)
                {
                    BloodKillerFromSky();
                    t -= 30;
                }
            }

            public void BloodKillerFromSky()
            {
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(50, 86, 0), 235, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(46, 88, 0), 225, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(70, 85, 0), 224, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(72, 84, 0), 230, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(93, 85, 0), 235, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(95, 95, 0), 225, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(105, 100, 0), 220, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(126, 100, 0), 230, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(70, 76, 0), 235, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(66, 78, 0), 225, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(90, 75, 0), 224, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(92, 74, 0), 230, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(113, 75, 0), 235, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(115, 85, 0), 225, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(125, 90, 0), 220, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(146, 90, 0), 230, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(85, 65, 0), 240, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(86, 63, 0), 250, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(90, 70, 0), 240, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(96, 81, 0), 240, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(99, 87, 0), 235, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(110, 96, 0), 220, 25, 0, "short", 3, false);
                gameObject.GetComponent<BeamShoot>().BeamBorn(new Vector3(113, 98, 0), 225, 25, 0, "short", 3, false);
            }
        }
        public class BeamShoot : MonoBehaviour
        {
            GameObject BEAM = HeroController.instance.grubberFlyBeamPrefabR;
            public void scattering(int n, string direction, int times, Vector3 place, float size)
            {
                StartCoroutine(DelayedExecution(0.5f));
                IEnumerator DelayedExecution(float time)
                {
                    yield return new WaitForSeconds(time);
                    var bossfsm = gameObject.LocateMyFSM("Control");
                    Vector3 BossPosition = gameObject.transform.position;
                    float angle0;
                    float angle1;
                    float deltaangle = 0;
                    if (n != 1)
                    {
                        deltaangle = 60 / (n - 1) - 5;
                    }
                    angle0 = -deltaangle * (n - 1) / 2f;
                    angle1 = 180 - deltaangle * (n - 1) / 2f;
                    if (direction == "L")
                    {
                        StartCoroutine(ReapeatTimes(times));
                        IEnumerator ReapeatTimes(int repeattimes)
                        {
                            bossfsm.SetState("Slash1 Antic");
                            for (int j = 0; j < repeattimes; j++)
                            {
                                for (int i = 0; i < n; i++)
                                {
                                    if (j % 2 == 0)
                                    {
                                        gameObject.GetComponent<BeamShoot>().BeamBorn(place, angle1 + i * deltaangle, 10, 2, "long", size, false);
                                    }
                                    if (j % 2 != 0)
                                    {
                                        gameObject.GetComponent<BeamShoot>().BeamBorn(place, angle1 + i * deltaangle + 30, 10, 2, "long", size, false);
                                    }
                                }
                                if (repeattimes == 1)
                                {
                                    yield return new WaitForSeconds(0f);
                                }
                                if (repeattimes != 1)
                                {
                                    if (j % 3 == 0)
                                    {
                                        bossfsm.SetState("Slash1");
                                    }
                                    if (j % 3 == 1)
                                    {
                                        bossfsm.SetState("Slash 2");
                                    }
                                    if (j % 3 == 2)
                                    {
                                        bossfsm.SetState("Slash 3");
                                    }
                                    yield return new WaitForSeconds(0.3f);
                                }
                            }
                        }
                    }
                    if (direction == "R")
                    {
                        StartCoroutine(ReapeatTimes(times));
                        IEnumerator ReapeatTimes(int repeattimes)
                        {
                            bossfsm.SetState("Slash1 Antic");
                            for (int j = 0; j < repeattimes; j++)
                            {
                                for (int i = 0; i < n; i++)
                                {
                                    if (j % 2 == 0)
                                    {
                                        gameObject.GetComponent<BeamShoot>().BeamBorn(place, angle0 + i * deltaangle, 10, 2, "long", size, false);
                                    }
                                    if (j % 2 != 0)
                                    {
                                        gameObject.GetComponent<BeamShoot>().BeamBorn(place, angle0 + i * deltaangle - 30, 10, 2, "long", size, false);
                                    }
                                }
                                if (repeattimes == 1)
                                {
                                    yield return new WaitForSeconds(0f);
                                }
                                if (repeattimes != 1)
                                {
                                    if (j % 3 == 0)
                                    {
                                        bossfsm.SetState("Slash1");
                                    }
                                    if (j % 3 == 1)
                                    {
                                        bossfsm.SetState("Slash 2");
                                    }
                                    if (j % 3 == 2)
                                    {
                                        bossfsm.SetState("Slash 3");
                                    }
                                    yield return new WaitForSeconds(0.3f);
                                }
                            }
                        }
                    }
                    if (direction == "L&R")
                    {
                        StartCoroutine(ReapeatTimes(times));
                        IEnumerator ReapeatTimes(int repeattimes)
                        {
                            for (int j = 0; j < repeattimes; j++)
                            {
                                for (int i = 0; i < n; i++)
                                {
                                    gameObject.GetComponent<BeamShoot>().BeamBorn(place, angle0 + i * deltaangle, 10, 2, "long", size, false);
                                    gameObject.GetComponent<BeamShoot>().BeamBorn(place, angle1 + i * deltaangle, 10, 2, "long", size, false);
                                }
                                if (repeattimes == 1)
                                {
                                    yield return new WaitForSeconds(0f);
                                }
                                if (repeattimes != 1)
                                {
                                    yield return new WaitForSeconds(0f);
                                }
                            }
                        }
                    }
                }
            }
            public void BeamBorn(Vector3 bornposition, float angle, float originspeed, float deltaspeed, string scale, float size, bool IfStomp)
            {
                float angle0 = angle;
                angle = angle * Mathf.PI / 180;
                var beam = Instantiate(BEAM, bornposition, Quaternion.Euler(0, 0, angle0));
                var dh = beam.GetComponent<DamageHero>();
                if (dh == null) dh = beam.AddComponent<DamageHero>();
                dh.enabled = true;
                dh.damageDealt = 2;
                StartCoroutine(DelayedExecution(0.04f));
                IEnumerator DelayedExecution(float time)
                {
                    yield return new WaitForSeconds(time);
                    beam.LocateMyFSM("Control").GetState("Active").GetAction<Wait>().time = 2000;
                    float scalex = beam.transform.localScale.x;
                    float scaley = beam.transform.localScale.y;
                    float scalez = beam.transform.localScale.z;
                    if (scale.Contains("long"))
                    {
                        scaley = scaley / 2;
                        scalex = scalex / 1.3f;
                    }
                    if (scale.Contains("short"))
                    {
                        scalex = scalex / 3;
                        scaley = scaley / 1.3f;
                    }
                    if (scale.Contains("special"))
                    {
                        scalex = scalex * 5;
                        scaley = scaley / 1.2f;
                    }
                    if (scale.Contains("?"))
                    {
                        scaley = -scaley;
                    }
                    beam.transform.localScale = new Vector3(scalex, scaley, scalez);
                    if (IfStomp == false)
                    {
                        beam.transform.localScale = beam.transform.localScale * size;
                    }
                    if (IfStomp == true)
                    {
                        Vector3 size0 = beam.transform.localScale;
                        beam.transform.localScale = size0 * size / 5f;
                        StartCoroutine(ReapeatTime(5));
                        IEnumerator ReapeatTime(int times)
                        {
                            for (int i = 0; i < times; i++)
                            {
                                beam.transform.localScale = size0 * size * (i + 1) / 5f;
                                yield return new WaitForSeconds(0.02f);
                            }
                        }
                    }
                    beam.layer = LayerMask.NameToLayer("Enemy Attack");
                    //beam.transform.eulerAngles = new Vector3(0, 0, angle0);
                    StartCoroutine(ReapeatTimes(40));
                    IEnumerator ReapeatTimes(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            float x = Mathf.Cos(angle) * originspeed;
                            float y = Mathf.Sin(angle) * originspeed;
                            beam.GetComponent<Rigidbody2D>().velocity = new Vector2(x, y);
                            originspeed += deltaspeed;
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                    var fsm = beam.LocateMyFSM("Control");
                    fsm.ChangeTransition("Active", "TERRAIN HIT", "Active");
                    var waitAction = fsm.GetState("Active").GetAction<HutongGames.PlayMaker.Actions.Wait>();
                    waitAction.time = 10f;
                    if (scale.Contains("Slash"))
                    {
                        StartCoroutine(delay(0.2f));
                        IEnumerator delay(float delaytime)
                        {
                            yield return new WaitForSeconds(delaytime);
                            beam.Recycle();
                        }
                    }
                    else
                    {
                        if (scale.Contains("Wait"))
                        {
                            StartCoroutine(RepeatAction(150));
                            IEnumerator RepeatAction(int times)
                            {
                                if (beam == null) yield break;

                                tk2dSprite tk = beam.GetComponent<tk2dSprite>();
                                if (tk == null) yield break;

                                Color c = tk.color;
                                float step = 1f / Mathf.Max(1, times);

                                for (int i = 0; i < times; i++)
                                {
                                    c.a = Mathf.Max(0f, c.a - step);
                                    tk.color = c;
                                    yield return new WaitForSeconds(0.02f);
                                }
                                c.a = 0f;
                                tk.color = c;
                                beam.Recycle();
                            }
                        }
                        else
                        {
                            StartCoroutine(DelayedChangeAngle(7f));
                            IEnumerator DelayedChangeAngle(float t)
                            {
                                yield return new WaitForSeconds(t);
                                beam.Recycle();
                            }
                        }
                    }
                }

            }
        }
        public class Sew : MonoBehaviour//一条线
        {
            public void dominate(float angle, Vector3 centreposition, float waittime)//角，位置,预警线存在时间
            {
                LoopMethod(1, angle, centreposition);
                StartCoroutine(DelayedExecution(waittime));
                IEnumerator DelayedExecution(float time)
                {
                    yield return new WaitForSeconds(time);
                    LoopMethod2(1, angle, centreposition);
                }

                void LoopMethod(int i, float Angle, Vector3 Centreposition)
                {
                    float angleR = i * Angle * Mathf.PI / 180;
                    float Angle2 = i * Angle;
                    float x = Mathf.Cos(angleR);
                    float y = Mathf.Sin(angleR);
                    var line = Instantiate(Lineprefab, Centreposition, Quaternion.Euler(0, 0, Angle2 + 90));
                    line.SetActive(true);
                    line.AddComponent<linekill>();
                    line.GetComponent<linekill>().Start(waittime);
                }
                void LoopMethod2(int i, float Angle, Vector3 Centreposition)
                {
                    StartCoroutine(Delayed(0.2f));
                    IEnumerator Delayed(float atime)
                    {
                        yield return new WaitForSeconds(atime);
                        float angleR = i * Angle * Mathf.PI / 180;
                        float Angle2 = i * Angle;
                        float x = Mathf.Cos(angleR);
                        float y = Mathf.Sin(angleR);
                        var line = Instantiate(Lineprefab, Centreposition, Quaternion.Euler(0, 0, Angle2 + 90));
                        line.SetActive(true);
                        line.AddComponent<linekill2>();
                        line.GetComponent<linekill2>().shoot(Centreposition, angleR);
                    }
                }

            }
        }
        public class linekill : MonoBehaviour
        {
            public void Update()
            {
                gameObject.GetComponent<MeshRenderer>().material.color = new Color(0.9f, 0.9f, 0.9f);
            }

            public void Start(float waittime)
            {
                StartCoroutine(Delayed(0.1f));
                IEnumerator Delayed(float atime)
                {
                    yield return new WaitForSeconds(atime);
                    gameObject.GetComponent<DeactivateAfter2dtkAnimation>().enabled = false;
                    gameObject.GetComponent<tk2dSpriteAnimator>().enabled = false;
                    gameObject.transform.localScale *= 2;
                    StartCoroutine(DelayedExecution(waittime));
                    IEnumerator DelayedExecution(float time)
                    {
                        yield return new WaitForSeconds(time);
                        gameObject.GetComponent<DeactivateAfter2dtkAnimation>().enabled = true;
                        gameObject.GetComponent<tk2dSpriteAnimator>().enabled = true;
                    }
                }
            }
        }
        public class linekill2 : MonoBehaviour
        {
            public void Update()
            {
                gameObject.GetComponent<MeshRenderer>().material.color = new Color(1f, 1f, 1f);
            }
            public void shoot(Vector2 Centreposition, float angleR)
            {
                StartCoroutine(DelayedGo(0.1f, Centreposition, angleR));
                IEnumerator DelayedGo(float time, Vector2 CentrePosition, float AngleR)
                {
                    yield return new WaitForSeconds(time);
                    go(CentrePosition, AngleR);
                }
            }
            public void go(Vector2 Centreposition, float angleR)
            {
                float lx = gameObject.transform.localScale.x;
                float ly = gameObject.transform.localScale.y;
                float x = Mathf.Cos(angleR);
                float y = Mathf.Sin(angleR);
                Vector2 nailplace = new Vector2(x, y)/10f;
                gameObject.transform.localScale = new Vector2(lx * 4, ly * 4);
                float Vx = 100 * Mathf.Cos(angleR);
                float Vy = 100 * Mathf.Sin(angleR);
                StartCoroutine(ReapeatTimes(10));
                IEnumerator ReapeatTimes(int repeattimes)
                {
                    var nail1 = Instantiate(NailPrefab, Centreposition + nailplace, Quaternion.Euler(0, 0, 0));
                    nail1.GetComponent<Rigidbody2D>().velocity = new Vector2(-Vx, -Vy);
                    var nail2 = Instantiate(NailPrefab, Centreposition - nailplace, Quaternion.Euler(0, 0, 0));
                    nail2.GetComponent<Rigidbody2D>().velocity = new Vector2(Vx, Vy);
                    nail1.GetComponent<MeshRenderer>().enabled = false;
                    nail1.transform.Find("Glow").gameObject.GetComponent<MeshRenderer>().enabled = false;
                    nail1.transform.Find("Beam").gameObject.GetComponent<MeshRenderer>().enabled = false;
                    nail2.GetComponent<MeshRenderer>().enabled = false;
                    nail2.transform.Find("Glow").gameObject.GetComponent<MeshRenderer>().enabled = false;
                    nail1.transform.Find("Beam").gameObject.GetComponent<MeshRenderer>().enabled = false;
                    yield return new WaitForSeconds(0.2f);
                }
            }
        }//织毛衣
        public class BossZeroDamage:MonoBehaviour
        {
            public void Start()
            {
                if (Boss == null) return;

                // 1) 本体根节点上的 DamageHero
                DamageHero rootDh = Boss.GetComponent<DamageHero>();
                if (rootDh != null) rootDh.damageDealt = 0;

                // 2) Colliders 子物体（接触伤害箱）
                Transform colliders = Boss.transform.Find("Colliders");
                if (colliders == null) return;

                for (int i = 0; i < colliders.childCount; i++)
                {
                    DamageHero dh = colliders.GetChild(i).GetComponent<DamageHero>();
                    if (dh != null) dh.damageDealt = 0;
                }

                Modding.Logger.Log("Boss 本体接触伤害已清零");
            }
        }
        public class Boss2ZeroDamage : MonoBehaviour
        {
            public void Start()
            {
                if (Boss2 == null) return;

                // 1) 本体根节点上的 DamageHero
                DamageHero rootDh = Boss2.GetComponent<DamageHero>();
                if (rootDh != null) rootDh.damageDealt = 0;

                // 2) Colliders 子物体（接触伤害箱）
                Transform colliders = Boss2.transform.Find("Colliders");
                if (colliders == null) return;

                for (int i = 0; i < colliders.childCount; i++)
                {
                    DamageHero dh = colliders.GetChild(i).GetComponent<DamageHero>();
                    if (dh != null) dh.damageDealt = 0;
                }

                Modding.Logger.Log("Boss2 本体接触伤害已清零");
            }
        }
        public class Slash : MonoBehaviour//闪身
        {
            public void slash(Vector3 aimposition)
            {
                var bossfsm = gameObject.LocateMyFSM("Control");
                gameObject.transform.position = aimposition;
                StartCoroutine(Delayedslash2(0f));
                IEnumerator Delayedslash2(float atime)
                {
                    yield return new WaitForSeconds(atime);
                    var glow2 = Instantiate(Glow, aimposition, Quaternion.Euler(0, 0, 0));
                    glow2.transform.localScale = glow2.transform.localScale * 3;
                    glow2.GetComponent<MeshRenderer>().material.color = new Color(0.8f, 0.8f, 0.8f);
                    glow2.SetActive(true);
                }
            }
        }
        public class Jumping : MonoBehaviour//跳
        {
            public void jump(Vector3 aimposition)
            {
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                StartCoroutine(Delayed(0.1f));
                IEnumerator Delayed(float atime)
                {
                    yield return new WaitForSeconds(atime);
                    bossfsmmethod.SetState("Aim Jump");
                    float deltax = aimposition.x - gameObject.transform.position.x;
                    float deltay = aimposition.y - gameObject.transform.position.y;
                    float x;
                    float y;
                    float z = gameObject.transform.position.z;
                    StartCoroutine(ReapeatTimes(40, deltax, deltay));
                    IEnumerator ReapeatTimes(int times, float dx, float dy)
                    {
                        float ax = 2 * deltax;
                        float ay = 2 * deltay;
                        for (int i = 0; i < times; i++)
                        {
                            x = gameObject.transform.position.x;
                            y = gameObject.transform.position.y;
                            x = x + (aimposition.x - x) * 0.06f;
                            y = y + (aimposition.y - y) * 0.06f;
                            gameObject.transform.position = new Vector3(x, y, z);
                            yield return new WaitForSeconds(0.01f);
                        }
                    }
                }
            }
            public void jump2(Vector3 aimposition)
            {
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                bossfsmmethod.SetState("Slash1 Antic");
                StartCoroutine(Delayed(0.1f));
                IEnumerator Delayed(float atime)
                {
                    yield return new WaitForSeconds(atime);
                    bossfsmmethod.SetState("Aim Jump");
                    float deltax = aimposition.x - gameObject.transform.position.x;
                    float deltay = aimposition.y - gameObject.transform.position.y;
                    float x;
                    float y;
                    float z = gameObject.transform.position.z;
                    StartCoroutine(ReapeatTimes(20, deltax, deltay));
                    IEnumerator ReapeatTimes(int times, float dx, float dy)
                    {
                        float ax = 2 * deltax;
                        float ay = 2 * deltay;
                        for (int i = 0; i < times; i++)
                        {
                            x = gameObject.transform.position.x;
                            y = gameObject.transform.position.y;
                            x = x + (aimposition.x - x) * 0.29f;
                            y = y + (aimposition.y - y) * 0.29f;
                            gameObject.transform.position = new Vector3(x, y, z);
                            yield return new WaitForSeconds(0.01f);
                        }
                    }
                }
            }
        }
        public class StompDown : MonoBehaviour
        {
            public void stompdown()
            {
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(ReapeatTimes(20));
                IEnumerator ReapeatTimes(int times)
                {
                    float deltay = 7 - gameObject.transform.position.y;
                    float y;
                    for (int i = 0; i < times; i++)
                    {
                        y = gameObject.transform.position.y + deltay / 40f;
                        if (gameObject.transform.position.y <= 11)
                        {
                            y = 11;
                            i = times;
                        }
                        gameObject.transform.position = new Vector3(gameObject.transform.position.x, y, gameObject.transform.position.z);
                        yield return new WaitForSeconds(0.01f);
                    }
                }
                StartCoroutine(delay(0.2f));
                IEnumerator delay(float delaytime)
                {
                    bossfsmmethod.SetState("Stomp Land");
                    StartCoroutine(delays(0.02f));
                    IEnumerator delays(float dt)
                    {
                        anim.ClipFps = 0.3f;
                        yield return new WaitForSeconds(dt);
                    }
                    yield return new WaitForSeconds(delaytime);
                }
            }
        }
        public class BossGravityControl : MonoBehaviour
        {
            public void Update()
            {
                gameObject.GetComponent<Rigidbody2D>().gravityScale = 0;
            }
        }
        public class DashEffectShow:MonoBehaviour
        {
            public void call(float angle,float speed,float size,Vector3 place)
            {
                float angleR = angle * Mathf.PI / 180;
                var effect = Instantiate(Dash_effect, place, Quaternion.Euler(0, 0, 0));
                var anim=effect.GetComponent<tk2dSpriteAnimator>();
                effect.transform.eulerAngles += new Vector3(0,0,angle-90);
                effect.transform.localScale *= size;
                effect.AddComponent<BossGravityControl>();
                effect.AddComponent<Rigidbody2D>();
                effect.GetComponent<Rigidbody2D>().velocity = new Vector2(Mathf.Cos(angleR), Mathf.Sin(angleR))*speed;
                var dh = effect.GetComponent<DamageHero>();
                if (dh == null) dh = effect.AddComponent<DamageHero>();
                dh.enabled = true;
                dh.damageDealt = 2;
                StartCoroutine(ReapeatAction(5));
                IEnumerator ReapeatAction(int times)
                {
                    for (int i = 0; i < times; i++)
                    {
                        anim.ClipFps *= 5;
                        yield return new WaitForSeconds(0.02f);
                    }
                }
            }
        }
        /*public class tk2d_and_place : MonoBehaviour//相机变换
        {
            public static GameObject Cam;
            float x;
            float y;
            public void Start()
            {
                var gc = GameCameras.instance.gameObject;
                var cp = gc.transform.Find("CameraParent");
                var cam = cp.transform.Find("tk2dCamera").gameObject;
                Cam = cam;
                x = Cam.GetComponent<CameraController>().xLimit;
                y = Cam.GetComponent<CameraController>().yLimit;

            }
            public void tk2DChangeSmoooth()
            {
                Cam.GetComponent<tk2dCamera>().ZoomFactor = 1;
                tk2dChange();
                StartCoroutine(ReapeatTimes(15));
                IEnumerator ReapeatTimes(int times)
                {
                    for (int i = 0; i < times; i++)
                    {
                        tk2dChange();
                        yield return new WaitForSeconds(0.01f);
                    }
                }
            }
            public void CamStart()
            {
                Cam.GetComponent<CameraController>().xLimit = 10000;
                Cam.GetComponent<CameraController>().yLimit = 10000;
                Invoke("CamStartRepeat", 1f);
            }
            public void CamStartRepeat()
            {
                Cam.GetComponent<CameraController>().xLimit = 10000;
                Cam.GetComponent<CameraController>().yLimit = 10000;
            }
            public void CamLockStart()
            {
                Cam.GetComponent<CameraController>().xLimit = x;
                Cam.GetComponent<CameraController>().yLimit = y;
                Invoke("CamLockStartRepeat", 1f);
            }
            public void CamLockStartRepeat()
            {
                Cam.GetComponent<CameraController>().xLimit = x;
                Cam.GetComponent<CameraController>().yLimit = y;
            }
            public void tk2dChange()
            {
                Cam.GetComponent<tk2dCamera>().ZoomFactor -= 0.02f;

            }
        }
        */
        public class tk2d_and_place : MonoBehaviour//相机变换
        {
            public static GameObject Cam;

            private float x;              // 记录的原 xLimit
            private float y;              // 记录的原 yLimit
            private float originalZoom;   // 记录的原 ZoomFactor

            private bool isBig;           // false = 小屏，true = 大屏
            private float checkTimer;     // 检测间隔计时

            public void Start()
            {
                var gc = GameCameras.instance.gameObject;
                var cp = gc.transform.Find("CameraParent");
                var cam = cp.transform.Find("tk2dCamera").gameObject;
                Cam = cam;

                x = Cam.GetComponent<CameraController>().xLimit;
                y = Cam.GetComponent<CameraController>().yLimit;
                originalZoom = Cam.GetComponent<tk2dCamera>().ZoomFactor;

                isBig = false;            // 初始状态：小屏

                Debug.Log($"[Cam] 原值: xLimit={x}, yLimit={y}, zoom={originalZoom}");
            }

            void Update()
            {
                if (Cam == null) return;

                checkTimer -= Time.deltaTime;
                if (checkTimer > 0f) return;
                checkTimer = 0.2f;        // 每 0.2 秒检测一次，避免每帧遍历场景

                bool hkPrime = ExistsHKPrime();

                if (hkPrime && !isBig)
                {
                    isBig = true;
                    Debug.Log("[Cam] 找到 HK Prime → 变大屏");
                    StopAllCoroutines();
                    tk2DChangeSmoooth();
                }
                else if (!hkPrime && isBig)
                {
                    isBig = false;
                    Debug.Log("[Cam] HK Prime 消失 → 变小屏");
                    StopAllCoroutines();
                    tk2DChangeSmallSmoooth();
                }
            }

            /// <summary>场景里是否存在 HK Prime（优先用 Boss 引用，避免全场景扫描）</summary>
            private static bool ExistsHKPrime()
            {
                if (Boss != null && Boss.name.Contains("HK Prime")) return true;

                foreach (var go in GameObject.FindObjectsOfType<GameObject>())
                {
                    if (go == null) continue;
                    if (go.name.Contains("HK Prime")) return true;
                }
                return false;
            }

            // ================== 变大屏（原函数，未修改） ==================

            public void tk2DChangeSmoooth()
            {
                Cam.GetComponent<tk2dCamera>().ZoomFactor = 1;
                tk2dChange();
                StartCoroutine(ReapeatTimes(15));
                IEnumerator ReapeatTimes(int times)
                {
                    for (int i = 0; i < times; i++)
                    {
                        tk2dChange();
                        yield return new WaitForSeconds(0.01f);
                    }
                }
            }

            // ================== 变小屏（新增：平滑回到原 ZoomFactor） ==================

            public void tk2DChangeSmallSmoooth()
            {
                StartCoroutine(RestoreZoom());
                IEnumerator RestoreZoom()
                {
                    var tk = Cam.GetComponent<tk2dCamera>();
                    if (tk == null) yield break;

                    float from = tk.ZoomFactor;
                    float t = 0f;
                    const float dur = 0.3f;

                    while (t < dur)
                    {
                        t += Time.deltaTime;
                        tk.ZoomFactor = Mathf.Lerp(from, originalZoom, Mathf.Clamp01(t / dur));
                        yield return null;
                    }

                    tk.ZoomFactor = originalZoom;
                    Debug.Log($"[Cam] 恢复小屏 zoom={originalZoom}");
                }
            }

            // ---------- 以下保持原样 ----------

            public void CamStart()
            {
                Cam.GetComponent<CameraController>().xLimit = 10000;
                Cam.GetComponent<CameraController>().yLimit = 10000;
                Invoke("CamStartRepeat", 1f);
            }

            public void CamStartRepeat()
            {
                Cam.GetComponent<CameraController>().xLimit = 10000;
                Cam.GetComponent<CameraController>().yLimit = 10000;
            }

            public void CamLockStart()
            {
                Cam.GetComponent<CameraController>().xLimit = x;
                Cam.GetComponent<CameraController>().yLimit = y;
                Invoke("CamLockStartRepeat", 1f);
            }

            public void CamLockStartRepeat()
            {
                Cam.GetComponent<CameraController>().xLimit = x;
                Cam.GetComponent<CameraController>().yLimit = y;
            }

            public void tk2dChange()
            {
                Cam.GetComponent<tk2dCamera>().ZoomFactor -= 0.02f;
            }
        }
        /*public class GroundSpawner : MonoBehaviour//场地变换
        {
            private static GameObject groundPrefab;
            public static void InitGroundPrefab()
            {
                if (groundPrefab != null) return;
                groundPrefab = GameObject.Find("GG_Arena_Prefab/Floor/GG_scenery_0014_7");
            }
            public static GameObject SpawnGround(Vector3 spawnPos)
            {
                InitGroundPrefab();
                GameObject newGround = Instantiate(groundPrefab, spawnPos, Quaternion.identity);
                float lx = newGround.transform.localScale.x * 100;
                float ly = newGround.transform.localScale.y / 20f;
                newGround.transform.localScale = new Vector3(lx, ly, 0);
                return newGround;
            }
        }*/
        // <summary>
        /// 屏幕抖动（直接位移 GameCameras 根节点，不会和相机控制器打架）
        /// 用法：
        ///     ScreenShake.Shake();                    // 默认 0.2 秒 / 0.2 幅度
        ///     ScreenShake.Shake(0.35f, 0.5f);         // 时长、幅度
        /// </summary>
        public class ScreenShake : MonoBehaviour
        {
            private static ScreenShake _instance;
            private static Transform _target;

            private Vector3 _basePos;      // 相机根的原始 localPosition（一般就是 0,0,0）
            private float _timer;
            private float _duration = 0.2f;
            private float _magnitude = 0.2f;

            /// <summary>触发一次抖动。duration 秒，magnitude 世界单位。</summary>
            public static void Shake(float duration = 0.6f, float magnitude = 0.4f)
            {
                if (_instance == null) Ensure();
                if (_instance == null) return;

                // 已有抖动时取“更长 / 更大”的那个，避免小抖动打断大抖动
                _instance._duration = Mathf.Max(0.01f, duration);
                _instance._timer = Mathf.Max(_instance._timer, _instance._duration);
                _instance._magnitude = Mathf.Max(_instance._magnitude, magnitude);
            }

            private static void Ensure()
            {
                if (_instance != null) return;
                if (GameCameras.instance == null) return;     // 菜单/加载中还没有相机

                var go = new GameObject("ScreenShake");
                Object.DontDestroyOnLoad(go);
                _instance = go.AddComponent<ScreenShake>();
                _instance.Init();
            }

            private void Init()
            {
                if (GameCameras.instance == null) return;

                // 抖整个相机根，而不是 CameraParent/tk2dCamera：
                // 根节点的位置没有别的系统每帧去写，不会和 CameraController 抢
                _target = GameCameras.instance.transform;
                _basePos = _target.localPosition;
            }

            private void LateUpdate()
            {
                if (_target == null)
                {
                    if (GameCameras.instance == null) return;
                    Init();
                    if (_target == null) return;
                }

                float k = 0f;
                if (_timer > 0f)
                {
                    k = _timer / _duration;          // 1 → 0 线性衰减
                    _timer -= Time.unscaledDeltaTime;
                }

                Vector3 offset = Vector3.zero;
                if (k > 0f)
                {
                    // 圆形随机抖动，幅度随剩余时间衰减
                    Vector2 r = Random.insideUnitCircle * (_magnitude * k);

                    // 想要更顺滑的抖动，把上面一行换成 Perlin 版本：
                    // float t = Time.unscaledTime * 30f;
                    // r = new Vector2(Mathf.PerlinNoise(t, 0f) - 0.5f,
                    //                 Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * (_magnitude * k);

                    offset = new Vector3(r.x, r.y, 0f);
                }

                _target.localPosition = _basePos + offset;

                if (k <= 0f) _magnitude = 0f;        // 结束后清掉，下次从小幅度重新开始
            }
        }
        public class InstantiateBoss2 : MonoBehaviour
        {
            public void Call()
            {
                Boss2 = Instantiate(Boss, new Vector3(36, 40, 0), Quaternion.identity);
                Boss2.AddComponent<BeamShoot>();
                Boss2.AddComponent<FsmChange>();
                Boss2.AddComponent<method>();
                Boss2.AddComponent<MeshRenderer>();
                Boss2.AddComponent<Slash>();
                Boss2.AddComponent<BossGravityControl>();
                Boss2.AddComponent<HPControl>();
                Boss2.AddComponent<Jumping>();
                Boss2.AddComponent<StompDown>();
                Boss2.AddComponent<ColorControl>();
                Boss.AddComponent<Boss2ZeroDamage>();
                Boss.GetComponent<DamageHero>().damageDealt = 0;
                GameObject Chain1 = Instantiate(Chain, new Vector3(51, 7.77f, 0), Quaternion.identity);
                Chain1.transform.rotation = Quaternion.Euler(0, 0, 90);
                GameObject Chain2 = Instantiate(Chain, new Vector3(57.3f, 7.77f, 0), Quaternion.identity);
                Chain2.transform.rotation = Quaternion.Euler(0, 0, 90);
                GameObject Chain3 = Instantiate(Chain, new Vector3(38.4f, 7.77f, 0), Quaternion.identity);
                Chain3.transform.rotation = Quaternion.Euler(0, 0, 90);
                GameObject Chain4 = Instantiate(Chain, new Vector3(32.1f, 7.77f, 0), Quaternion.identity);
                Chain4.transform.rotation = Quaternion.Euler(0, 0, 90);
            }
        }
        public class ColorControl : MonoBehaviour
        {
            public void Update()
            {
                Boss2.GetComponent<MeshRenderer>().material.color = new Color(0.6f, 0.6f, 0.6f);
            }
            public void Start()
            {
                Boss2.LocateMyFSM("Control").GetState("Stomp Down").AddMethod(() =>
                {
                    Boss2.GetComponent<StompDown>().stompdown();
                });
                Boss2.LocateMyFSM("Control").GetState("Dash").AddMethod(() =>
                {
                    if (Hero.transform.position.x > Boss2.transform.position.x)
                    {
                        Boss2.GetComponent<Rigidbody2D>().velocity = new Vector3(120, 0, 0);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position- new Vector3(0, 0.5f, 0), 0, 120, 0, "special", 1.2f, true);
                    }
                    if (Hero.transform.position.x < Boss2.transform.position.x)
                    {
                        Boss2.GetComponent<Rigidbody2D>().velocity = new Vector3(-120, 0, 0);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position - new Vector3(0, 0.5f, 0), 180, 120, 0, "special?", 1.2f, true);
                    }
                });
                Boss2.LocateMyFSM("Control").GetState("Slash1").AddMethod(() =>
                {
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position + new Vector3(1, -0.5f, 0), 0, 0, 0, "shortSlash", 1.8f, false);
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position + new Vector3(-1, -0.5f, 0), 180, 0, 0, "shortSlash?", 1.8f, false);
                });
                Boss2.LocateMyFSM("Control").GetState("Slash 2").AddMethod(() =>
                {
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position + new Vector3(1, -0.5f, 0), 0, 0, 0, "shortSlash", 1.8f, false);
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position + new Vector3(-1, -0.5f, 0), 180, 0, 0, "shortSlash?", 1.8f, false);
                });
                Boss2.LocateMyFSM("Control").GetState("Slash 3").AddMethod(() =>
                {
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position + new Vector3(1, -0.5f, 0), 0, 0, 0, "shortSlash", 1.8f, false);
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position + new Vector3(-1, -0.5f, 0), 180, 0, 0, "shortSlash?", 1.8f, false);
                });
            }
        }
        public class HPControl : MonoBehaviour
        {
            float t = 0;
            public void Start()
            {
                Boss.GetComponent<HealthManager>().hp = 2400;
                Boss2.GetComponent<HealthManager>().hp = 2400;
                t++;
            }
            public void Update()
            {
                HealthManager hm1 = Boss.GetComponent<HealthManager>();
                HealthManager hm2 = Boss2.GetComponent<HealthManager>();
                if (hm1 == null || hm2 == null) return;
                if (t == 1)
                {
                    if (hm1.hp > hm2.hp)
                    {
                        hm1.hp = hm2.hp;
                    }
                    if (hm1.hp < hm2.hp)
                    {
                        hm2.hp = hm1.hp;
                    }
                }
            }
        }
        //
        public class BlastCall : MonoBehaviour
        {
            public void blastcall(Vector3 position)
            {
                float chanseSpeedFactor = 0.04f;
                float speedReduceFactor = 1.025f;
                var blast= Instantiate(Blast1, gameObject.transform.position + position, Quaternion.Euler(0, 0, 0));
                blast.GetComponent<LittleBlastControl>().On(true, chanseSpeedFactor, speedReduceFactor, position);
            }
        }
        public class LittleBlastControl : MonoBehaviour
        {
            bool IsChanse = false;
            float ChanseSpeedFactor;
            float SpeedReduceFactor;
            public void On(bool isChanse, float chanseSpeedFactor, float speedReduceFactor, Vector3 chansePosition)
            {
                IsChanse = isChanse;
                ChanseSpeedFactor = chanseSpeedFactor;
                SpeedReduceFactor = speedReduceFactor;
                if (isChanse)
                {
                    ChanseLoop(0.2f);
                }
                gameObject.transform.Find("Blast").gameObject.SetActive(false);
                gameObject.transform.Find("Blast").gameObject.SetActive(true);
            }
            void ChanseLoop(float waittime)
            {
                StartCoroutine(delay(waittime));
                IEnumerator delay(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    float d = Vector3.Distance(gameObject.transform.position,Boss.transform.position);
                    for (int i = 0; i < 100; i++)
                    {
                        gameObject.transform.position += (Boss.transform.position- gameObject.transform.position)/d;
                        yield return new WaitForSeconds(0.02f);
                    }    
                }
            }
        }
        public static class BgmLoader
        {
            public static AudioClip Clip { get; private set; }

            private const string SubFolder = "Resources";
            private const string FileName = "极影.mp3";

            private static bool _started;

            public static void Load()
            {
                if (_started) return;
                _started = true;

                GameObject go = new GameObject("BgmLoader");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<BgmLoaderRunner>();
            }

            public static IEnumerator LoadRoutine()
            {
                string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

                // 优先 Resources\极影.mp3，其次 DLL 同目录的 极影.mp3
                string file = Path.Combine(dir, SubFolder, FileName);
                if (!File.Exists(file)) file = Path.Combine(dir, FileName);

                if (!File.Exists(file))
                {
                    Modding.Logger.LogError("[Bgm] 找不到 " + file);
                    yield break;
                }

                string url = new Uri(file).AbsoluteUri;

                using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
                {
                    yield return req.SendWebRequest();

                    if (req.isNetworkError || req.isHttpError)
                    {
                        Modding.Logger.LogError("[Bgm] 加载失败: " + req.error);
                        yield break;
                    }

                    Clip = DownloadHandlerAudioClip.GetContent(req);

                    if (Clip == null)
                    {
                        Modding.Logger.LogError("[Bgm] 解码失败");
                        yield break;
                    }

                    Modding.Logger.Log($"[Bgm] 极影.mp3 已加载, {Clip.length:F1}s");

                    // 异步加载比 Initialize 晚，加载完后补做一次 cue 替换
                    if (TitleHelper.BossTitle != null)
                        TitleHelper.ReplaceMusicCue(TitleHelper.BossTitle);
                }
            }
        }

        public class BgmLoaderRunner : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return BgmLoader.LoadRoutine();
            }
        }
        // ================== 报幕 ==================
        public static class TitleHelper
        {
            public static GameObject BossTitle;
            private static GameObject _current;

            public static void Prepare(GameObject bg)
            {
                if (bg == null)
                {
                    Modding.Logger.LogError("[Title] Boss Control 为空");
                    return;
                }

                for (int i = bg.transform.childCount - 1; i >= 0; i--)
                {
                    Transform obj = bg.transform.GetChild(i);
                    if (obj == null) continue;

                    if (obj.name == "White Fader")
                    {
                        var sr = obj.GetComponent<SpriteRenderer>();
                        if (sr != null) { sr.color = new Color(0, 0, 0, 1); sr.enabled = false; }
                    }
                    else if (obj.name == "Boss Title")
                    {
                        SetTitleWhite(obj);
                    }
                    else
                    {
                        obj.gameObject.Recycle();
                    }
                }

                if (bg.GetComponent<BossTitleControl>() == null)
                    bg.AddComponent<BossTitleControl>();

                PlayMakerFSM fsm = bg.LocateMyFSM("Control");
                if (fsm != null)
                {
                    FsmState waitState = FindState(fsm, "Wait for Hero Pos");
                    if (waitState != null)
                    {
                        waitState.AddMethod(() =>
                        {
                            if (fsm != null) fsm.SetState("Battle Start");
                        });
                    }

                    FsmState battle = FindState(fsm, "Battle Start");
                    if (battle != null)
                    {
                        for (int i = 0; i < 6 && battle.Actions.Length > 0; i++)
                            battle.RemoveAction(0);
                    }

                    Wait titleWait = FindWait(fsm, "Title Up");
                    if (titleWait != null) titleWait.time.Value = 0.8f;

                    Wait flashWait = FindWait(fsm, "Flash Up");
                    if (flashWait != null && flashWait.time.Value > 0.4f) flashWait.time.Value = 0.4f;
                }

                // ★ 照 无极之源：直接改模板 Title Up 的 MusicCue.clip
                ReplaceMusicCue(bg);

                bg.SetActive(true);
                BossTitle = bg.gameObject;

                Modding.Logger.Log("[Title] 模板准备完成");
            }

            public static GameObject Spawn(Vector3 pos)
            {
                if (BossTitle == null)
                {
                    Modding.Logger.LogError("[Title] BossTitle 为空，先调用 Prepare");
                    return null;
                }

                if (_current != null) Object.Destroy(_current);

                _current = Object.Instantiate(BossTitle, pos, Quaternion.Euler(0, 0, 0));

                var ctrl = _current.GetComponent<BossTitleControl>();
                if (ctrl == null) ctrl = _current.AddComponent<BossTitleControl>();

                _current.SetActive(true);
                ctrl.On();

                Object.Destroy(_current, 3f);
                return _current;
            }

            public static void HideTitle()
            {
                if (_current != null) { Object.Destroy(_current); _current = null; }
                BossTitleControl.BannerActive = false;
            }

            // ================== 音乐替换（无极同款） ==================

            /// <summary>把 Title Up 里 ApplyMusicCue 的 MusicCue.channelInfos[0].clip 换成 极影</summary>
            internal static void ReplaceMusicCue(GameObject root)
            {
                if (root == null) return;

                if (BgmLoader.Clip == null) return;   // 异步还没加载完，加载完会再调一次

                PlayMakerFSM fsm = root.LocateMyFSM("Control");
                FsmState st = FindState(fsm, "Title Up");
                if (st == null)
                {
                    Modding.Logger.LogError("[Bgm] 找不到 Title Up 状态");
                    return;
                }

                foreach (FsmStateAction a in st.Actions)
                {
                    if (!(a is ApplyMusicCue cue)) continue;

                    MusicCue mc = cue.musicCue.Value as MusicCue;
                    if (mc == null)
                    {
                        Modding.Logger.LogError("[Bgm] ApplyMusicCue.musicCue 为空");
                        continue;
                    }

                    MusicCue.MusicChannelInfo[] infos =
                        ReflectionHelper.GetField<MusicCue, MusicCue.MusicChannelInfo[]>(mc, "channelInfos");

                    if (infos == null || infos.Length == 0)
                    {
                        Modding.Logger.LogError("[Bgm] channelInfos 为空");
                        continue;
                    }

                    ReflectionHelper.SetField(infos[0], "clip", BgmLoader.Clip);
                    Modding.Logger.Log("[Bgm] Title Up 音乐已替换为 极影");
                    return;
                }

                Modding.Logger.LogError("[Bgm] Title Up 里没有 ApplyMusicCue");
            }

            // ================== 工具 ==================

            internal static FsmState FindState(PlayMakerFSM fsm, string name)
            {
                if (fsm == null || fsm.FsmStates == null) return null;

                foreach (FsmState st in fsm.FsmStates)
                    if (st != null && st.Name == name) return st;

                return null;
            }

            internal static Wait FindWait(PlayMakerFSM fsm, string stateName)
            {
                FsmState st = FindState(fsm, stateName);
                if (st == null || st.Actions == null) return null;

                foreach (FsmStateAction a in st.Actions)
                    if (a is Wait w) return w;

                return null;
            }

            internal static void SetTitleWhite(Transform title)
            {
                if (title == null) return;

                var tmp = title.GetComponent<TextMeshPro>();
                if (tmp != null)
                {
                    tmp.color = Color.white;
                    ForceMaterialWhite(tmp);
                    FillTextIfEmpty(tmp, title.name);
                }

                Transform sub = title.Find("Boss Title (1)");
                if (sub != null)
                {
                    var tmp2 = sub.GetComponent<TextMeshPro>();
                    if (tmp2 != null)
                    {
                        tmp2.color = Color.white;
                        ForceMaterialWhite(tmp2);
                    }
                }
            }

            internal static void ForceMaterialWhite(TextMeshPro tmp)
            {
                if (tmp == null) return;

                Material mat = tmp.fontMaterial;
                if (mat == null) return;

                if (mat.HasProperty("_FaceColor")) mat.SetColor("_FaceColor", Color.white);
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", Color.white);
                if (mat.HasProperty("_UnderlayColor")) mat.SetColor("_UnderlayColor", Color.white);
            }

            internal static void FillTextIfEmpty(TextMeshPro tmp, string nodeName)
            {
                if (tmp == null || !string.IsNullOrEmpty(tmp.text)) return;

                bool zh = Language.Language.CurrentLanguage() == Language.LanguageCode.ZH;

                tmp.text = nodeName.Contains("(1)")
                    ? (zh ? "登峰之剑" : "The peak of swordmaster")
                    : (zh ? "极影" : "Zenymbra");
            }
        }

        // ================== 报幕控制 ==================
        public class BossTitleControl : MonoBehaviour
        {
            public static bool BannerActive;
            private bool _fading;
            private const float CoverFade = 0.3f;
            private const float FadeDelay = 0.5f;
            private const float MaxWait = 1.7f;
            private const int CoverOrder = 30000;
            private const int TitleOrder = 30001;

            private Transform _title;
            private TextMeshPro _tmpMain;
            private TextMeshPro _tmpSub;

            // 照 无极之源 BossTitleControl.Start()：克隆体上再改一次 cue
            void Start()
            {
                TitleHelper.ReplaceMusicCue(gameObject);
            }

            public void On()
            {
                BannerActive = true;
                _fading = false;
                CreateCover();

                _title = transform.Find("Boss Title");
                if (_title != null)
                {
                    _title.gameObject.SetActive(true);

                    _tmpMain = _title.GetComponent<TextMeshPro>();
                    if (_tmpMain != null)
                    {
                        _tmpMain.enabled = true;
                        _tmpMain.gameObject.SetActive(true);
                        TitleHelper.FillTextIfEmpty(_tmpMain, _title.name);
                        TitleHelper.ForceMaterialWhite(_tmpMain);

                        Color c = _tmpMain.color;
                        c.r = 1f; c.g = 1f; c.b = 1f; c.a = 1f;
                        _tmpMain.color = c;
                    }

                    Transform sub = _title.Find("Boss Title (1)");
                    if (sub != null)
                    {
                        sub.gameObject.SetActive(true);
                        _tmpSub = sub.GetComponent<TextMeshPro>();
                        if (_tmpSub != null)
                        {
                            _tmpSub.enabled = true;
                            TitleHelper.ForceMaterialWhite(_tmpSub);

                            Color c = _tmpSub.color;
                            c.r = 1f; c.g = 1f; c.b = 1f; c.a = 1f;
                            _tmpSub.color = c;
                        }
                    }
                }
                else
                {
                    Modding.Logger.LogError("[Title] 找不到 Boss Title");
                }

                Transform fader = transform.Find("White Fader");
                if (fader != null)
                {
                    var sr = fader.GetComponent<SpriteRenderer>();
                    if (sr != null) sr.enabled = false;
                }

                RaiseTitleAboveCover();

                // ★ 照 无极之源：手动触发 ApplyMusicCue
                PlayTitleMusic();

                PlayMakerFSM fsm = gameObject.LocateMyFSM("Control");
                if (fsm != null) fsm.SetState("Flash Up");

                StartCoroutine(FadeCoverOut(fsm));
            }

            void LateUpdate()
            {
                if (!BannerActive) return;

                RaiseTitleAboveCover();
                KeepWhite();
            }

            private void KeepWhite()
            {
                if (_tmpMain != null)
                {
                    Color c = _tmpMain.color;

                    if (!_fading)
                    {
                        // 显示阶段：强制纯白 + 不透明，压过 FadeGroup
                        if (c.r < 1f || c.g < 1f || c.b < 1f || c.a < 1f)
                            _tmpMain.color = Color.white;
                    }
                    else if (c.r < 1f || c.g < 1f || c.b < 1f)
                    {
                        _tmpMain.color = new Color(1f, 1f, 1f, c.a);
                    }
                }

                if (_tmpSub != null)
                {
                    Color c = _tmpSub.color;

                    if (!_fading)
                    {
                        if (c.r < 1f || c.g < 1f || c.b < 1f || c.a < 1f)
                            _tmpSub.color = Color.white;
                    }
                    else if (c.r < 1f || c.g < 1f || c.b < 1f)
                    {
                        _tmpSub.color = new Color(1f, 1f, 1f, c.a);
                    }
                }
            }

            private void PlayTitleMusic()
            {
                PlayMakerFSM fsm = gameObject.LocateMyFSM("Control");
                FsmState st = TitleHelper.FindState(fsm, "Title Up");
                if (st == null) return;

                foreach (FsmStateAction a in st.Actions)
                {
                    if (!(a is ApplyMusicCue cue)) continue;

                    cue.OnEnter();
                    break;
                }

                foreach (AudioSource src in GetComponentsInChildren<AudioSource>(true))
                {
                    if (src == null) continue;
                    src.minDistance = 99999f;
                    src.maxDistance = 99999f;
                }
            }

            private static Sprite _pixel;

            private static Sprite Pixel()
            {
                if (_pixel != null) return _pixel;

                Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();

                _pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
                return _pixel;
            }

            private void CreateCover()
            {
                Camera cam = GameCameras.instance != null ? GameCameras.instance.mainCamera : null;
                if (cam == null) return;

                if (transform.Find("TitleCover") != null) return;

                var go = new GameObject("TitleCover");
                go.transform.SetParent(transform, false);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Pixel();
                sr.color = new Color(0f, 0f, 0f, 1f);
                sr.sortingLayerName = "Default";
                sr.sortingOrder = CoverOrder;

                float h = cam.orthographicSize * 2f;
                float w = h * cam.aspect;

                go.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
                go.transform.localScale = new Vector3(w * 1.2f, h * 1.2f, 1f);
            }

            private void RaiseTitleAboveCover()
            {
                if (_title == null) return;

                foreach (Renderer r in _title.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.sortingLayerName = "Default";
                    r.sortingOrder = TitleOrder;
                    r.enabled = true;
                }
            }

            private IEnumerator FadeCoverOut(PlayMakerFSM fsm)
            {
                float elapsed = 0f;

                while (elapsed < MaxWait && fsm != null && fsm.ActiveStateName != "Flash Down")
                {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }

                yield return new WaitForSecondsRealtime(FadeDelay);
                _fading = true;      // ★ 从这一刻起才让 alpha 参与渐变
                Transform cover = transform.Find("TitleCover");
                SpriteRenderer sr = cover != null ? cover.GetComponent<SpriteRenderer>() : null;

                Color coverStart = sr != null ? sr.color : Color.clear;
                Color mainStart = _tmpMain != null ? _tmpMain.color : Color.clear;
                Color subStart = _tmpSub != null ? _tmpSub.color : Color.clear;

                float t = 0f;
                while (t < CoverFade)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / CoverFade);

                    if (sr != null) { Color c = coverStart; c.a = Mathf.Lerp(coverStart.a, 0f, k); sr.color = c; }
                    if (_tmpMain != null) { Color c = mainStart; c.a = Mathf.Lerp(mainStart.a, 0f, k); _tmpMain.color = c; }
                    if (_tmpSub != null) { Color c = subStart; c.a = Mathf.Lerp(subStart.a, 0f, k); _tmpSub.color = c; }

                    yield return null;
                }

                if (cover != null) Destroy(cover.gameObject);
                _fading = false;
                BannerActive = false;
            }
        }
        /// <summary>摆好 White Fader / Boss Title，然后进入 Flash Up</summary>




        public class DarkController : MonoBehaviour
        {
            public static DarkController Instance;

            private const float FadeTime = 0.5f;

            // 不参与变黑的层（名字按你游戏里的实际层名写）
            private static readonly string[] ExcludeLayerNames =
            {
            "Attack", "Enemy Attack", "Enemy", "Player"
        };

            private class Target
            {
                public tk2dSprite tk;
                public SpriteRenderer sr;
                public MeshRenderer mr;
                public Material mat;
                public Color original;

                public bool Alive => tk != null || sr != null || mat != null;

                public void Set(Color c)
                {
                    if (tk != null) tk.color = c;
                    else if (sr != null) sr.color = c;
                    else if (mat != null) mat.color = c;
                }
            }

            private List<Target> current;
            private Coroutine routine;

            void Awake() { Instance = this; }

            void OnDestroy()
            {
                // 卸载/销毁时把颜色还原，避免世界一直是黑的
                if (current != null) Apply(current, 0f);
            }

            public void BecomeDark(float time)
            {
                if (routine != null)
                {
                    StopCoroutine(routine);
                    if (current != null) Apply(current, 0f);   // 还原上一次
                    routine = null;
                }
                routine = StartCoroutine(DoDark(time));
            }

            private IEnumerator DoDark(float holdTime)
            {
                List<Target> items = Collect();

                // 1) 0.5s 变黑
                yield return Fade(items, true);

                // 2) 保持
                if (holdTime > 0f) yield return new WaitForSeconds(holdTime);

                // 3) 0.5s 变回
                yield return Fade(items, false);

                routine = null;
            }

            private IEnumerator Fade(List<Target> items, bool toBlack)
            {
                float t = 0f;
                while (t < FadeTime)
                {
                    t += Time.deltaTime;
                    float p = Mathf.Clamp01(t / FadeTime);
                    Apply(items, toBlack ? p : 1f - p);
                    yield return null;
                }
                Apply(items, toBlack ? 1f : 0f);
            }

            private static void Apply(List<Target> items, float amount)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    Target it = items[i];
                    if (it == null || !it.Alive) continue;
                    it.Set(Color.Lerp(it.original, Color.black, amount));
                }
            }

            private List<Target> Collect()
            {
                var excluded = new HashSet<int>();
                foreach (string n in ExcludeLayerNames)
                {
                    int l = LayerMask.NameToLayer(n);
                    if (l >= 0) excluded.Add(l);
                }

                var list = new List<Target>();

                foreach (Renderer r in FindObjectsOfType<Renderer>())
                {
                    if (r == null) continue;

                    GameObject go = r.gameObject;
                    if (go == null || excluded.Contains(go.layer)) continue;

                    // tk2d 精灵：用顶点色
                    tk2dSprite tk = r.GetComponent<tk2dSprite>();
                    if (tk != null)
                    {
                        list.Add(new Target { tk = tk, original = tk.color });
                        continue;
                    }

                    // 普通 SpriteRenderer
                    SpriteRenderer sr = r as SpriteRenderer;
                    if (sr != null)
                    {
                        list.Add(new Target { sr = sr, original = sr.color });
                        continue;
                    }

                    // 普通 MeshRenderer（取材质实例，避免污染共享材质）
                    MeshRenderer mr = r as MeshRenderer;
                    if (mr != null)
                    {
                        Material m = mr.material;
                        if (m == null || !m.HasProperty("_Color")) continue;
                        list.Add(new Target { mr = mr, mat = m, original = m.color });
                    }
                }

                current = list;
                Modding.Logger.Log("[Dark] 收集到 " + list.Count + " 个渲染器");
                return list;
            }
        }
        public static class DarkEffect
        {
            public static void Dark(float time)
            {
                if (DarkController.Instance == null)
                {
                    var go = new GameObject("DarkController");
                    UnityEngine.Object.DontDestroyOnLoad(go);   // 注意写全名，避免 Object 二义
                    go.AddComponent<DarkController>();
                }
                DarkController.Instance.BecomeDark(time);
            }
        }




        // 这些名字里 Vignette 挂在骑士(HeroController)身上，跨场景常驻：第一次挑战 Recycle 掉之后
        // 就永久没了，再挑战时 GameObject.Find 返回 null，而 ObjectPool.Recycle(null) 会抛
        // ArgumentNullException，把下面整段 setup（地板/组件/AddMethod）全掐死。找不到就跳过。
        private static void RecycleIfExists(string name)
        {
            var go = GameObject.Find(name);
            if (go == null)
            {
                if (Instance != null) Instance.LogError("极影: 未找到 " + name + "，跳过 Recycle");
                return;
            }
            go.Recycle();
        }


        private void PlayMakerFsM_Start(On.PlayMakerFSM.orig_Start orig, PlayMakerFSM self)
        {
            orig(self);
            if (!Settings.Enabled) return;
            if (self.gameObject.name == "HK Prime Blast (1)")
            {
                Blast1 = self.gameObject;
                Blast1.transform.Find("Blast").gameObject.SetActive(false);
                Blast1.transform.Find("Blast").gameObject.SetActive(true);
                Blast1.AddComponent<LittleBlastControl>();
            }
            if (self.gameObject.name == "Knight") 
            {
                Hero = self.gameObject;
                if (Hero.GetComponent<tk2d_and_place>() == null)
                {
                    Hero.AddComponent<tk2d_and_place>();
                }
                if (Hero.GetComponent<SoulControl>() == null)
                {
                    Hero.AddComponent<SoulControl>();
                }
                if (self.gameObject.GetComponent<SpiralFireBallShoot>() == null)
                {
                    self.gameObject.AddComponent<SpiralFireBallShoot>();
                }
            }
            if (self.gameObject.name == "Burst Line" && self.FsmName == "Control")
            {
                self.gameObject.AddComponent<LineprefabFsm_Change>();
            }
            if (self.gameObject.name == "HK Prime" && self.FsmName == "Stun Control")
            {
                self.gameObject.AddComponent<StunFsm_Change>();
            }
            if (self.gameObject.name == "HK Prime Blast (1)" && self.FsmName == "Control")
            {
                self.gameObject.AddComponent<BlastFsm_Change>();
            }
            if (self.gameObject.name == "HK Prime" && self.FsmName == "Control")
            {
                //改地图背景
                RecycleIfExists("Vignette");
                RecycleIfExists("throne");
                RecycleIfExists("GG_scenery_0020_1");
                RecycleIfExists("Godseeker Crowd");
                RecycleIfExists("black_fader_GG (5)");
                RecycleIfExists("black_fader_GG (2)");
                RecycleIfExists("GG_scenery_0014_7 (15)");
                GameObject[] all = GameObject.FindObjectsOfType<GameObject>();
                foreach (var obj in all)
                {
                    if ((obj.name.Contains("chain") && !obj.name.Contains("final_boss_chain (9)") && !obj.name.Contains("final_boss_chain (1)") && !obj.name.Contains("final_boss_chain (2)")))
                    {
                        obj.SetActive(false);
                    }
                    if (obj.name.Contains("final_boss_chain (9)"))
                    {
                        obj.transform.rotation = Quaternion.Euler(0, 0, 90);
                        obj.transform.position = new Vector3(44.7f, 7.77f, 0);
                        Chain = obj;
                    }
                    if (obj.name.Contains("GG_scenery_0007_14") || obj.name.Contains("GG_scenery_0000_21") || obj.name.Contains("GG_scenery_0017_4") || obj.name.Contains("GG_scenery_0014_7") || obj.name.Contains("GG_scenery_0016_5") || obj.name.Contains("GG_scenery_0016_5") || obj.name.Contains("GG_scenery_0013_8") || obj.name.Contains("GG_scenery_0015_6") || obj.name.Contains("gold_egg"))
                    {
                        obj.SetActive(false);
                    }
                    if (obj.name.Contains("black_fader_GG"))
                    {
                        obj.SetActive(false);
                    }
                    if (obj.name.Contains("gg_pillar_corner_large")|| obj.name.Contains("SceneBorder") || obj.name.Contains("clouds") || obj.name.Contains("Lock Zone") || obj.name.Contains("GG_Arena_PrefabGG") || obj.name.Contains("Edge"))
                    {
                        obj.Recycle();
                    }
                    if (obj.name.Contains("HK_glow_wall"))
                    {
                        obj.transform.position += new Vector3(2, 0, 0);
                    }
                    if (obj.name == "Enemy Wall")
                    {
                        obj.transform.position += new Vector3(2, 0, 0);
                    }
                    if (obj.name.Contains("TileMap Render Data"))
                    {
                        var sceneMap = obj.transform.Find("Scenemap").gameObject;
                        var chunk1 = sceneMap.transform.Find("Chunk 0 1").gameObject;
                        var chunk0 = sceneMap.transform.Find("Chunk 0 0").gameObject;
                        chunk0.SetActive(false);
                        chunk1.transform.position = chunk1.transform.position + new Vector3(-20, 3, 0);
                        chunk1.transform.localScale = new Vector3(chunk1.transform.localScale.x * 4, chunk1.transform.localScale.y / 1.05f, chunk1.transform.localScale.z);
                        chunk1.GetComponent<MeshRenderer>().enabled = false;
                    }
                }
                //改地图背景
                Boss = self.gameObject;
                NailPrefab = self.GetState("SmallShot LowHigh").GetAction<FlingObjectsFromGlobalPoolTime>().gameObject.Value;
                Lineprefab = NailPrefab.transform.Find("Beam").gameObject;
                Glow = NailPrefab.transform.Find("Glow").gameObject;
                Dash_effect =self.GetState("Plume Gen").GetAction<SpawnObjectFromGlobalPool>(0).gameObject.Value;
                GeoRain.boss = Boss;
                Boss.AddComponent<BeamShoot>();
                Boss.AddComponent<FsmChange>();
                Boss.AddComponent<method>();
                Boss.AddComponent<MeshRenderer>();
                Boss.AddComponent<Slash>(); 
                Boss.AddComponent<DashEffectShow>(); 
                Boss.AddComponent<BossGravityControl>();
                Boss.AddComponent<Jumping>();
                Boss.AddComponent<Sew>();
                Boss.AddComponent<StompDown>();
                Boss.AddComponent<BlastCall>();
                Boss.AddComponent<BossZeroDamage>();
                Boss.GetComponent<DamageHero>().damageDealt = 0;
                Boss.AddComponent<InstantiateBoss2>();
                if (self.gameObject.GetComponent<BeamShoot>() == null)
                {
                    self.gameObject.AddComponent<BeamShoot>();
                }
                self.GetState("Intro 1").AddMethod(() =>
                {
                    Boss.transform.position = new Vector3(Boss.transform.position.x, 10.5f, 0);
                });
                self.GetState("Intro 6").AddMethod(() =>
                {
                    Boss2.LocateMyFSM("Control").SetState("Intro 6");
                });
                self.GetState("Slash1").AddMethod(() =>
                {
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position+new Vector3(1,-0.5f,0),0,0,0,"shortSlash",1.8f,false);
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position + new Vector3(-1, -0.5f, 0), 180, 0, 0, "shortSlash?", 1.8f, false);
                });
                self.GetState("Slash 2").AddMethod(() =>
                {
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position + new Vector3(1, -0.5f, 0), 0, 0, 0, "shortSlash", 1.8f, false);
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position + new Vector3(-1, -0.5f, 0), 180, 0, 0, "shortSlash?", 1.8f, false);
                });
                self.GetState("Slash 3").AddMethod(() =>
                {
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position + new Vector3(1, -0.5f, 0), 0, 0, 0, "shortSlash", 1.8f, false);
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position + new Vector3(-1, -0.5f, 0), 180, 0, 0, "shortSlash?", 1.8f, false);
                });
                self.GetState("HUD Out").AddMethod(() =>
                {
                    Boss.transform.localScale = Boss.transform.localScale / 1.5f;
                    Boss.AddComponent<bloodkillerfromsky>();
                    Boss.GetComponent<bloodkillerfromsky>().BloodKillerFromSky();
                    Boss.AddComponent<GravityControl>();
                    Boss.AddComponent<InstantiateBoss2>().Call();
                });
                self.GetState("Intro Roar").AddMethod(() =>
                {
                    Boss.AddComponent<GeoRain>();
                    TitleHelper.Spawn(new Vector3(0, 0, 0));
                });
                self.GetState("Pause").AddMethod(() =>
                {
                });
                self.GetState("Slash1 Recover").AddMethod(() =>
                {

                });
                self.GetState("Stomp Down").AddMethod(() =>
                {
                    Boss.GetComponent<StompDown>().stompdown();
                });
                self.GetState("Dash").AddMethod(() =>
                {
                    if (Hero.transform.position.x > Boss.transform.position.x)
                    {
                        Boss.GetComponent<Rigidbody2D>().velocity = new Vector3(120, 0, 0);
                        Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position - new Vector3(0,0.5f, 0), 0, 120, 0, "special", 1.2f, false);
                        //Boss.GetComponent<DashEffectShow>().call(0,10,1.5f,Boss.transform.position);
                    }
                    if (Hero.transform.position.x < Boss.transform.position.x)
                    {
                        Boss.GetComponent<Rigidbody2D>().velocity = new Vector3(-120, 0, 0);
                        Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position - new Vector3(0,0.5f, 0), 180, 120, 0, "special?", 1.2f, false);
                    }
                    Boss.GetComponent<tk2dSpriteAnimator>().ClipFps /= 10;
                });
                self.GetState("Focus Charge").AddMethod(() =>
                {
                    Boss.GetComponent<tk2dSpriteAnimator>().ClipFps/=2;
                }
                );
                self.GetState("Ball Up").AddMethod(() =>
                {
                    Boss.GetComponent<tk2dSpriteAnimator>().ClipFps /= 2;
                }
                );
                self.GetState("Focus Burst").AddMethod(() =>
                {
                    Boss.GetComponent<tk2dSpriteAnimator>().ClipFps /= 2;
                }
                );
                self.GetState("SmallShot LowHigh").AddMethod(() =>
                {
                    /*Vector3 bossposition = self.gameObject.transform.position ;
                    int n = 0;
                    Vector3 hp3 = HeroController.instance.transform.position;
                    Boss.GetComponent<SpiralFireBallShoot>().firefirefire(bossposition, n, hp3);
                    n++;
                    Boss.GetComponent<SpiralFireBallShoot>().firefirefire(bossposition, n, hp3);
                    n++;
                    Boss.GetComponent<SpiralFireBallShoot>().firefirefire(bossposition, n, hp3);
                    n++;
                    Boss.GetComponent<SpiralFireBallShoot>().firefirefire(bossposition, n, hp3);
                    n++;
                    Boss.GetComponent<SpiralFireBallShoot>().firefirefire(bossposition, n, hp3);
                    n = 0;
                    */

                }
                );
                /*self.GetState("Set Idle Time").AddMethod(() =>
                {
                    
                });*/
                self.GetState("Choice P1").AddMethod(() =>
                {
                    self.GetComponent<method>().RandomAction0();
                    //
                    RecycleIfExists("final_boss_room_0016_tall_symb3 (3)");
                });
                self.GetState("Choice P2").AddMethod(() =>
                {
                    Boss.GetComponent<method>().RandomAction1();
                    RecycleIfExists("final_boss_room_0016_tall_symb3");
                });
                self.GetState("Choice P3").AddMethod(() =>
                {
                    if(Boss.GetComponent<HealthManager>().hp<=500)
                    {
                        self.GetComponent<method>().RandomAction3();
                        RecycleIfExists("final_boss_room_0016_tall_symb3 (1)");
                    }
                    else
                    {
                        self.GetComponent<method>().RandomAction2();
                        RecycleIfExists("final_boss_room_0016_tall_symb3 (2)");
                    }
                });
            }
        }






        public class BlastFsm_Change : MonoBehaviour
        {
            public void Start()
            {
                var BlastFsm = gameObject.LocateMyFSM("Control");
                BlastFsm.GetState("Blast").GetAction<Wait>(1).time = 2;
            }
        }
        public class LineprefabFsm_Change : MonoBehaviour
        {
            public void Start()
            {
                var lineprefabfsm = gameObject.LocateMyFSM("Control");
                lineprefabfsm.GetState("Burst").GetAction<EaseFloat>().delay.Value = 2f;
            }
        }
        public class StunFsm_Change : MonoBehaviour
        {
            public void Start()
            {
                ////硬直////
                var stunfsm = gameObject.LocateMyFSM("Stun Control");
                stunfsm.ChangeTransition("Max Check", "FINISHED", "Idle");
                stunfsm.ChangeTransition("Max Check", "STUN", "Idle");
            }
        }
        public class FsmChange : MonoBehaviour
        {
            public void Start()
            {
                var bossfsm = gameObject.LocateMyFSM("Control");
                //bossfsm.ChangeTransition("Intro Idle", "FINISHED", "Set Idle Time");
                bossfsm.ChangeTransition("Recover", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Slash1 Recover", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Slash2 Recover", "FINISHED", "Recover");
                //bossfsm.ChangeTransition("SmallShot Recover", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Close React", "COUNTER", "Idle");
                bossfsm.ChangeTransition("Close React", "EVADE", "Idle");
                bossfsm.ChangeTransition("Jump Recover", "FINISHED", "Jump Recover");
                bossfsm.ChangeTransition("Tele Out", "FINISHED", "Recover");
                //bossfsm.ChangeTransition("Set Phase HP", "FINISHED", "Init");
                bossfsm.ChangeTransition("Slash3 Recover", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Stomp Recover", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Recollider", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Focus Wait", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Dash End", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Tendril Recover", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Jump Antic", "FINISHED", "Recover");
                bossfsm.ChangeTransition("Dstab Air", "LAND", "Stomp Antic");
                bossfsm.ChangeTransition("Slash1 Antic", "FINISHED", "Recover");
                bossfsm.GetState("Set Phase HP").GetAction<GetHP>(0).storeValue.Value = 2400;
                bossfsm.GetState("Set Phase HP").GetAction<IntOperator>(2).integer1.Value = 2400;
                bossfsm.GetState("Set Phase HP").GetAction<IntOperator>(2).storeResult.Value = 1300;
                bossfsm.GetState("Set Phase HP").GetAction<IntOperator>(3).integer1.Value = 1300;
                bossfsm.GetState("Set Phase HP").GetAction<IntOperator>(3).storeResult.Value = 2000;
                bossfsm.GetState("Phase?").GetAction<IntCompare>(1).integer2.Value=2000; 
                bossfsm.GetState("Phase?").GetAction<IntCompare>(2).integer2.Value = 1300;
                bossfsm.GetState("Slash1").GetAction<SetVelocity2d>(3).x = 0;
                bossfsm.GetState("Slash 2").GetAction<SetVelocity2d>(3).x = 0;
                bossfsm.GetState("Slash 3").GetAction<SetVelocity2d>(2).x = 0;
                bossfsm.GetState("Stomp Down").GetAction<ActivateGameObject>(0).activate = false;
                bossfsm.GetState("Stomp Land").GetAction<ActivateAllChildren>(5).activate = false;
                bossfsm.GetState("Jump").GetAction<SetVelocity2d>(5).x = 0;
                bossfsm.GetState("Jump").GetAction<SetVelocity2d>(5).y = 0;
                bossfsm.GetState("Dash").GetAction<SetVelocity2d>(4).x = 0;
                bossfsm.GetState("Stomp Down").GetAction<SetVelocity2d>(9).y = 0;
                bossfsm.GetState("Stomp Land").GetAction<SetPosition>(0).y = 12f;
                bossfsm.GetState("Choice P1").RemoveAction(0);
                bossfsm.GetState("Choice P2").RemoveAction(0);
                bossfsm.GetState("Choice P3").RemoveAction(1);
                bossfsm.GetState("Focus Burst").RemoveAction(0);
                bossfsm.GetState("Intro Roar").GetAction<SendEventByName>(10).sendEvent="DOWN";
                bossfsm.GetState("Intro Roar").GetAction<ApplyMusicCue>(11).delayTime.Value = 0.5f;
                bossfsm.GetState("Plume Gen").RemoveAction(3);
                bossfsm.GetState("Plume Gen").RemoveAction(0);
                bossfsm.GetState("Slash1").RemoveAction(6);
                bossfsm.GetState("Slash 2").RemoveAction(4);
                bossfsm.GetState("Slash 3").RemoveAction(3);
                bossfsm.GetState("Dash").RemoveAction(6);
                bossfsm.GetState("Dash").RemoveAction(7);
                bossfsm.GetState("Dash").RemoveAction(9);
            }
        }
        public class method : MonoBehaviour
        {
            private readonly List<int> pool0 = new List<int>();       // 本轮还没轮到的方法编号
            private readonly System.Random rng0 = new System.Random(); // 不用 Random，避免和 UnityEngine.Random 二义

            /// <summary>随机执行 Method12/13/14/15 中本轮还没执行过的一个；四个执行完自动开始新一轮</summary>
            public void RandomAction0()
            {
                // 牌堆空了 → 重新洗牌（0~3 代表四个方法）
                if (pool0.Count == 0)
                {
                    pool0.Add(0);
                    pool0.Add(1);
                    pool0.Add(2);
                    pool0.Add(3);
                    pool0.Add(4);
                    pool0.Add(5);
                    pool0.Add(6);
                    pool0.Add(7);
                    pool0.Add(8);
                    pool0.Add(9);
                    pool0.Add(10);
                    for (int i = pool0.Count - 1; i > 0; i--)
                    {
                        int j = rng0.Next(i + 1);
                        int tmp = pool0[i];
                        pool0[i] = pool0[j];
                        pool0[j] = tmp;
                    }
                }

                // 抽一张丢掉 = 不放回，保证本轮内不重复
                int last = pool0.Count - 1;
                int pick = pool0[last];
                pool0.RemoveAt(last);

                switch (pick)
                {
                    case 0: Method01(); break;
                    case 1: Method02(); break;
                    case 2: Method03(); break;
                    case 3: Method04(); break;
                    case 4: Method05(); break;
                    case 5: Method06(); break;
                    case 6: Method07(); break;
                    case 7: Method08(); break;
                    case 8: Method09(); break;
                    case 9: Method010(); break;
                    case 10: Method011(); break;
                }
            }
            private readonly List<int> pool1 = new List<int>();
            private readonly System.Random rng1 = new System.Random(System.Guid.NewGuid().GetHashCode());

            private bool first1 = true;      // 第一次强制走 p1_p2

            public void RandomAction1()
            {
                // ---- 第一次固定调用 p1_p2，之后不再参与随机 ----
                if (first1)
                {
                    first1 = false;
                    p1_p2();
                    Boss.GetComponent<HealthManager>().hp = 1999;
                    Boss2.GetComponent<HealthManager>().hp = 1999;
                    return;
                }

                if (pool1.Count == 0) RefillPool1();

                int idx = pool1.Count - 1;
                int pick = pool1[idx];
                pool1.RemoveAt(idx);

                switch (pick)
                {
                    case 0: Method12(); break;
                    case 1: Method13(); break;
                    case 2: Method14(); break;
                    case 3: Method15(); break;
                    default:
                        Modding.Logger.LogError("[Pool1] 未知编号: " + pick);
                        break;
                }
            }

            private void RefillPool1()
            {
                pool1.Add(0);
                pool1.Add(1);
                pool1.Add(2);
                pool1.Add(3);

                for (int i = pool1.Count - 1; i > 0; i--)
                {
                    int j = rng1.Next(i + 1);
                    int tmp = pool1[i];
                    pool1[i] = pool1[j];
                    pool1[j] = tmp;
                }
            }
            private readonly List<int> pool2 = new List<int>();
            private readonly System.Random rng2 = new System.Random(System.Guid.NewGuid().GetHashCode());
            private bool first2 = true;      // 第一次调用标记

            /// <summary>随机执行 Method21~Method29 中本轮还没执行过的一个；第一次调用时把 Boss / Boss2 血量设为 1400</summary>
            public void RandomAction2()
            {
                // ---- 第一次调用：设置血量 ----
                if (first2)
                {
                    first2 = false;
                    Boss.GetComponent<HealthManager>().hp = 1299;
                    Boss2.GetComponent<HealthManager>().hp = 1299;
                }

                // ---- 牌堆空了 → 重新洗牌 ----
                if (pool2.Count == 0)
                {
                    pool2.Add(0);
                    pool2.Add(1);
                    pool2.Add(2);
                    pool2.Add(3);
                    pool2.Add(4);
                    pool2.Add(5);
                    pool2.Add(6);
                    pool2.Add(7);
                    pool2.Add(8);

                    for (int i = pool2.Count - 1; i > 0; i--)
                    {
                        int j = rng2.Next(i + 1);
                        int tmp = pool2[i];
                        pool2[i] = pool2[j];
                        pool2[j] = tmp;
                    }
                }

                // ---- 抽一张丢掉（不放回） ----
                int last = pool2.Count - 1;
                int pick = pool2[last];
                pool2.RemoveAt(last);

                switch (pick)
                {
                    case 0: Method21(); break;
                    case 1: Method22(); break;
                    case 2: Method23(); break;
                    case 3: Method24(); break;
                    case 4: Method25(); break;
                    case 5: Method26(); break;
                    case 6: Method27(); break;
                    case 7: Method28(); break;
                    case 8: Method29(); break;
                    default:
                        Modding.Logger.LogError("[Pool2] 未知编号: " + pick);
                        break;
                }
            }
            private readonly List<int> pool3 = new List<int>(); 
            private readonly System.Random rng3 = new System.Random(); 
            private bool first3 = true;   
            public void RandomAction3()
            {
                if (first3)
                {
                    first3 = false;
                    Boss.GetComponent<HealthManager>().hp = 400;
                    Boss2.GetComponent<HealthManager>().hp = 400;
                }
                if (pool3.Count == 0)
                {
                    pool3.Add(0);
                    pool3.Add(1);
                    pool3.Add(2);
                    pool3.Add(3);
                    for (int i = pool3.Count - 1; i > 0; i--)
                    {
                        int j = rng3.Next(i + 1);
                        int tmp = pool3[i];
                        pool3[i] = pool3[j];
                        pool3[j] = tmp;
                    }
                }

                // 抽一张丢掉 = 不放回，保证本轮内不重复
                int last = pool3.Count - 1;
                int pick = pool3[last];
                pool3.RemoveAt(last);
                switch (pick)
                {
                    case 0: Method30(); break;
                    case 1: Method31(); break;
                    case 2: Method32(); break;
                    case 3: Method33(); break;
                }
            }
            /// <P1技能组>///////
            public void Method01()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                ///////////////////////
                StartCoroutine(DelayedAction1(0.1f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    float offset = UnityEngine.Random.value < 0.5f ? 10f : -10f;
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + offset, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction2(0.6f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss.transform.position.y;
                        float size = 1;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                if (i == 0)
                                {
                                    size = 1.3f;
                                }
                                if (i == 1 || i == 2)
                                {
                                    size = 1;
                                }
                                if (i >= 3)
                                {
                                    size = 1 / 1.3f;
                                    bp = bp + new Vector3(0, 2, 0);
                                }
                                if (deltax == 0)
                                {
                                    if (deltay > 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 90, 25, 0, "long", size, false);
                                    }
                                    if (deltay < 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 270, 25, 0, "long", size, false);
                                    }
                                    if (deltay == 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", size, false);
                                    }
                                }
                                if (deltax != 0)
                                {
                                    if (deltay == 0)
                                    {
                                        if (deltax > 0)
                                        {
                                            deltay = 0;
                                        }
                                        if (deltax < 0)
                                        {
                                            deltay = -0.01f;
                                        }
                                    }
                                    Boss.GetComponent<BeamShoot>().BeamBorn(gameObject.transform.position, (Mathf.Atan2(deltay, deltax)) * Mathf.Rad2Deg, 25, 0, "long", size, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction3(1.8f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            /// <summary>
            /// /////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
            /// </summary>

            public void Method02()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                ///////////////////////
                StartCoroutine(DelayedAction1(0.1f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    float offset = UnityEngine.Random.value < 0.5f ? 10f : -10f;
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + offset, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction2(0.6f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss.transform.position.y;
                        float size = 1;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                if (i == 0)
                                {
                                    size = 1.3f;
                                }
                                if (i == 1 || i == 2)
                                {
                                    size = 1;
                                }
                                if (i >= 3)
                                {
                                    size = 1 / 1.3f;
                                    bp = bp + new Vector3(0, 2, 0);
                                }
                                if (deltax == 0)
                                {
                                    if (deltay > 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 90, 25, 0, "long", size, false);
                                    }
                                    if (deltay < 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 270, 25, 0, "long", size, false);
                                    }
                                    if (deltay == 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", size, false);
                                    }
                                }
                                if (deltax != 0)
                                {
                                    if (deltay == 0)
                                    {
                                        if (deltax > 0)
                                        {
                                            deltay = 0;
                                        }
                                        if (deltax < 0)
                                        {
                                            deltay = -0.01f;
                                        }
                                    }
                                    Boss.GetComponent<BeamShoot>().BeamBorn(gameObject.transform.position, (Mathf.Atan2(deltay+5, deltax)) * Mathf.Rad2Deg, 25, 0, "long", size, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction3(1.8f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            /// <summary>
            /// ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
            /// </summary>
            public void Method03()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                ///////////////////////
                StartCoroutine(DelayedAction1(0.1f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    float offset = UnityEngine.Random.value < 0.5f ? 10f : -10f;
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x+offset, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction2(0.6f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss.transform.position.y;
                        float size = 1;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                if (i == 0)
                                {
                                    size = 1.3f;
                                }
                                if (i == 1 || i == 2)
                                {
                                    size = 1;
                                }
                                if (i >= 3)
                                {
                                    size = 1 / 1.3f;
                                    bp = bp + new Vector3(0, 2, 0);
                                }
                                if (deltax == 0)
                                {
                                    if (deltay > 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 90, 25, 0, "long", size, false);
                                    }
                                    if (deltay < 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 270, 25, 0, "long", size, false);
                                    }
                                    if (deltay == 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", size, false);
                                    }
                                }
                                if (deltax != 0)
                                {
                                    if (deltay == 0)
                                    {
                                        if (deltax > 0)
                                        {
                                            deltay = 0;
                                        }
                                        if (deltax < 0)
                                        {
                                            deltay = -0.01f;
                                        }
                                    }
                                    Boss.GetComponent<BeamShoot>().BeamBorn(gameObject.transform.position, (Mathf.Atan2(deltay-5, deltax)) * Mathf.Rad2Deg, 25, 0, "long", size, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction3(1.8f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method04()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                StartCoroutine(DelayedAction2(0.1f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x+10, 18, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                        StartCoroutine(stop(0.02f));
                        StartCoroutine(start(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActionses(0.7f));
                        IEnumerator DelayedActionses(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 9.5f, 0), 180, 25, 1, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.5f, 0), 180, 25, 0.7f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1,9.5f, 0), 180, 25, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(DelayedAction3(1.0f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method05()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                StartCoroutine(DelayedAction2(0.1f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 10, 18, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                        StartCoroutine(stop(0.02f));
                        StartCoroutine(start(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActionses(0.7f));
                        IEnumerator DelayedActionses(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5f, 0), 180, 25, 1, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.2f, 0), 180, 25, 0.7f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 5.2f, 0), 180, 25, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(DelayedAction3(1.0f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method06()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                StartCoroutine(DelayedAction2(0.1f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 10, 18, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                        StartCoroutine(stop(0.02f));
                        StartCoroutine(start(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActionses(0.7f));
                        IEnumerator DelayedActionses(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 10f, 0), 0, 25, 1, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 10f, 0), 0, 25, 0.7f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 10f, 0), 0, 25, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(DelayedAction3(1.0f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method07()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                StartCoroutine(DelayedAction2(0.1f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 10, 18, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                        StartCoroutine(stop(0.02f));
                        StartCoroutine(start(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActionses(0.7f));
                        IEnumerator DelayedActionses(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.5f, 0), 0, 25, 1, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.7f, 0), 0, 25, 0.7f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 5.7f, 0), 0, 25, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(DelayedAction3(1.0f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method08()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(DelayedAction1(0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                }
                StartCoroutine(DelayedAction4(0.05f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 4, 10.5f, 0));
                }
                StartCoroutine(DelayedAction5(0.45f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction6(1.6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 14f, 0));
                    }
                }
                StartCoroutine(DelayedAction7(1.9f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 1.2f;
                }
                StartCoroutine(DelayedAction8(3.0f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1");
                }
                StartCoroutine(DelayedAction9(3.1f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(62, 14f, 0), 180, 5, 2, "common", 7f, true);
                }
                StartCoroutine(DelayedAction10(3.1f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            
            public void Method09()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(DelayedAction1(0.0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                }
                StartCoroutine(DelayedAction4(0.05f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 4, 10.5f, 0));
                }
                StartCoroutine(DelayedAction5(0.35f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction6(1.6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 14f, 0));
                    }
                }
                StartCoroutine(DelayedAction7(1.9f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 1.2f;
                }
                StartCoroutine(DelayedAction8(3.1f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1");
                }
                StartCoroutine(DelayedAction9(3.1f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(28, 17f, 0), 0, 5, 2, "common", 7f, true);
                }
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
                StartCoroutine(DelayedAction10(3.1f));
            }
            public void Method010()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(DelayedAction1(0.0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                }
                StartCoroutine(DelayedAction4(0.05f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 4, 10.5f, 0));
                }
                StartCoroutine(DelayedAction5(0.35f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction6(1.6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1");
                }
                StartCoroutine(DelayedAction10(2f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method011()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(DelayedAction1(0.0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                }
                StartCoroutine(DelayedAction4(0.05f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 4, 10.5f, 0));
                }
                StartCoroutine(DelayedAction5(0.35f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction6(1.6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1");
                }
                StartCoroutine(DelayedAction10(2f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
            ///转阶段
            public void p1_p2()
            {
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(DelayedAction0(0f));
                IEnumerator DelayedAction0(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(48, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Pos Check");
                    StartCoroutine(BlastEvery02s());
                    IEnumerator BlastEvery02s()
                    {
                        var blast = Boss.GetComponent<BlastCall>();
                        for (int i = 0; i < 7; i++)
                        {
                            float x = Random.Range(-20f, 20f);   // -13 <= x < 13
                            float y = Random.Range(-10f, 13f);   // -10 <= y < 20

                            blast.blastcall(new Vector3(x, y, 0f));
                            blast.blastcall(new Vector3(y, x, 0f));
                            yield return new WaitForSeconds(0.2f);
                        }
                    }
                }
                StartCoroutine(DelayedAction2(3.4f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            ///P2技能组 
            /// </summary>
            public void Method11()
            {
                ///////////////////////////////////////
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                IEnumerator DelayedAction_later(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    gameObject.GetComponent<Slash>().slash(new Vector3(54, 80, 0));
                }
                ///////////////////////////////////////
                StartCoroutine(DelayedAction1(0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    gameObject.GetComponent<Slash>().slash(new Vector3(62, 13, 0));
                    StartCoroutine(DelayedAction_later(0.1f));
                }
                StartCoroutine(DelayedAction2(0.3f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    gameObject.GetComponent<Slash>().slash(new Vector3(63, 16, 0));
                    gameObject.GetComponent<BeamShoot>().scattering(4, "L&R", 1, new Vector3(63, 16, 0), 1.5f);
                    StartCoroutine(DelayedAction_later(0.1f));
                }
                StartCoroutine(DelayedAction3(0.6f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    gameObject.GetComponent<Slash>().slash(new Vector3(30, 10, 0));
                    gameObject.GetComponent<BeamShoot>().scattering(4, "L&R", 1, new Vector3(26, 8, 0), 1.5f);
                    StartCoroutine(DelayedAction_later(0.1f));
                }
                StartCoroutine(DelayedAction4(0.9f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    gameObject.GetComponent<Slash>().slash(new Vector3(26, 16, 0));
                    StartCoroutine(DelayedAction_later(0.1f));
                }
                StartCoroutine(DelayedAction5(1.2f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    gameObject.GetComponent<Slash>().slash(new Vector3(30, 10.5f, 0));
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 1.5f;
                }
                StartCoroutine(DelayedAction6(2.5f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method12()
            {
                ///////////////////////
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Stop();
                }
                IEnumerator start2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Play();
                }
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                IEnumerator Boss2DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss2.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss2.transform.position.y;
                        float size = 1;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = gameObject.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    boss2fsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    boss2fsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    boss2fsmmethod.SetState("Slash 3");
                                }
                                ///////
                                if (i == 0)
                                {
                                    size = 1.3f;
                                }
                                if (i == 1 || i == 2)
                                {
                                    size = 1;
                                }
                                if (i >= 3)
                                {
                                    size = 1 / 1.3f;
                                    bp = bp + new Vector3(0, 2, 0);
                                }
                                if (deltax == 0)
                                {
                                    if (deltay > 0)
                                    {
                                        Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 90, 25, 0, "long", size, false);
                                    }
                                    if (deltay < 0)
                                    {
                                        Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 270, 25, 0, "long", size, false);
                                    }
                                    if (deltay == 0)
                                    {
                                        Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", size, false);
                                    }
                                }
                                if (deltax != 0)
                                {
                                    if (deltay == 0)
                                    {
                                        if (deltax > 0)
                                        {
                                            deltay = 0;
                                        }
                                        if (deltax < 0)
                                        {
                                            deltay = -0.01f;
                                        }
                                    }
                                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, (Mathf.Atan2(deltay, deltax)) * Mathf.Rad2Deg, 25, 0, "long", size, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                ///////////////////////
                StartCoroutine(Begin(0f));
                IEnumerator Begin(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.LocateMyFSM("Control").SetState("Recover");
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(60, 10.5f, 0));
                    }
                }
                StartCoroutine(later(0.3f));
                IEnumerator later(float delaime)
                {
                    yield return new WaitForSeconds(delaime);
                    StartCoroutine(DelayedAction2(0f));
                    IEnumerator DelayedAction2(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        bossfsmmethod.SetState("Slash1 Antic");
                        StartCoroutine(DelayedActions(0.1f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            float deltax = Hero.transform.position.x - Boss.transform.position.x - 1;
                            float deltay = Hero.transform.position.y - Boss.transform.position.y;
                            float size = 1;
                            StartCoroutine(ReapeatAction(0.1f));
                            IEnumerator ReapeatAction(float deltaTime)
                            {
                                for (int i = 0; i < 5; i++)
                                {
                                    Vector3 bp = Boss.transform.position;
                                    if (i == 0 || i == 3)
                                    {
                                        bossfsmmethod.SetState("Slash1");
                                    }
                                    if (i == 1 || i == 4)
                                    {
                                        bossfsmmethod.SetState("Slash 2");
                                    }
                                    if (i == 2)
                                    {
                                        bossfsmmethod.SetState("Slash 3");
                                    }
                                    ///////
                                    if (i == 0)
                                    {
                                        size = 1.3f;
                                    }
                                    if (i == 1 || i == 2)
                                    {
                                        size = 1;
                                    }
                                    if (i >= 3)
                                    {
                                        size = 1 / 1.3f;
                                        bp = bp + new Vector3(0, 2, 0);
                                    }
                                    if (deltax == 0)
                                    {
                                        if (deltay > 0)
                                        {
                                            Boss.GetComponent<BeamShoot>().BeamBorn(bp, 90, 25, 0, "long", size, false);
                                        }
                                        if (deltay < 0)
                                        {
                                            Boss.GetComponent<BeamShoot>().BeamBorn(bp, 270, 25, 0, "long", size, false);
                                        }
                                        if (deltay == 0)
                                        {
                                            Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", size, false);
                                        }
                                    }
                                    if (deltax != 0)
                                    {
                                        if (deltay == 0)
                                        {
                                            if (deltax > 0)
                                            {
                                                deltay = 0;
                                            }
                                            if (deltax < 0)
                                            {
                                                deltay = -0.01f;
                                            }
                                        }
                                        Boss.GetComponent<BeamShoot>().BeamBorn(gameObject.transform.position, (Mathf.Atan2(deltay, deltax)) * Mathf.Rad2Deg, 25, 0, "long", size, false);
                                    }
                                    yield return new WaitForSeconds(deltaTime);
                                }
                                StartCoroutine(stop(0.3f));
                                StartCoroutine(start(0.4f));
                            }
                        }
                    }
                    StartCoroutine(DelayedAction3(1.3f));
                    IEnumerator DelayedAction3(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Jumping>().jump2(new Vector3(62, 16, 0));
                    }
                    StartCoroutine(DelayedAction2(2f));
                    StartCoroutine(Boss2DelayedAction2(2.8f));
                    IEnumerator Boss2DelayedAction2(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 5, 0));
                    }
                    StartCoroutine(Boss2DelayedAction1(3.3f));
                    StartCoroutine(DelayedAction2(3.3f));
                    StartCoroutine(Boss2DelayedAction3(4.7f));
                    IEnumerator Boss2DelayedAction3(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 4, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction4(4.7f));
                    IEnumerator DelayedAction4(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 4, 10.5f, 0));
                    }
                    StartCoroutine(Boss2DelayedAction4(5f));
                    IEnumerator Boss2DelayedAction4(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        boss2fsmmethod.SetState("Slash1 Antic");
                        anim2.ClipFps /= 2;
                    }
                    StartCoroutine(DelayedAction5(5f));
                    IEnumerator DelayedAction5(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        bossfsmmethod.SetState("Slash1 Antic");
                        anim.ClipFps /= 2;
                    }
                    StartCoroutine(Boss2DelayedAction5(6.3f));
                    IEnumerator Boss2DelayedAction5(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 4, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction6(6.3f));
                    IEnumerator DelayedAction6(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 4, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction7(6.8f));
                    IEnumerator DelayedAction7(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Jumping>().jump2(new Vector3(32, 16, 0));
                    }
                    StartCoroutine(Boss2DelayedAction6(6.8f));
                    IEnumerator Boss2DelayedAction6(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Jumping>().jump2(new Vector3(60, 16, 0));
                    }
                    StartCoroutine(BossDelayedAction8(7.3f));
                    IEnumerator BossDelayedAction8(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 16, 0));
                        StartCoroutine(DelayedAction(0.05f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<Slash>().slash(new Vector3(60, 10.5f, 0));
                        }
                    }
                    StartCoroutine(Boss2DelayedAction8(7.3f));
                    IEnumerator Boss2DelayedAction8(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Slash>().slash(new Vector3(60, 16, 0));
                        StartCoroutine(DelayedAction(0.05f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss2.GetComponent<Slash>().slash(new Vector3(60, 67, 0));
                            boss2fsmmethod.SetState("Recover");
                        }
                    }
                    StartCoroutine(DelayedAction2(7.5f));
                    StartCoroutine(DelayedAction2(8.8f));
                    StartCoroutine(DelayedAction2(10.1f));
                    StartCoroutine(DelayedAction8(11.4f));
                    IEnumerator DelayedAction8(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        bossfsmmethod.SetState("Dash Antic");
                        anim.ClipFps /= 1.5f;
                    }
                    StartCoroutine(DelayedAction9(13f));
                    IEnumerator DelayedAction9(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        bossfsmmethod.SetState("Set Idle Time");
                    }
                }
            }
            public void Method13()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                ////////////////////
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                IEnumerator stop2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Stop();
                }
                IEnumerator start2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Play();
                }
                IEnumerator Delayed_Action(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss.transform.position.y;
                        float size = 1;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                if (i == 0)
                                {
                                    size = 1.3f;
                                }
                                if (i == 1 || i == 2)
                                {
                                    size = 1;
                                }
                                if (i >= 3)
                                {
                                    size = 1 / 1.3f;
                                }
                                if (deltax == 0)
                                {
                                    if (deltay > 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 90, 25, 0, "long", size, false);
                                    }
                                    if (deltay < 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 270, 25, 0, "long", size, false);
                                    }
                                    if (deltay == 0)
                                    {
                                        Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", size, false);
                                    }
                                }
                                if (deltax != 0)
                                {
                                    if (deltay == 0)
                                    {
                                        if (deltax > 0)
                                        {
                                            deltay = 0;
                                        }
                                        if (deltax < 0)
                                        {
                                            deltay = -0.01f;
                                        }
                                    }
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, (Mathf.Atan2(deltay, deltax)) * Mathf.Rad2Deg, 25, 0, "long", size, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                IEnumerator Boss2Delayed_Action(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss2.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss2.transform.position.y;
                        float size = 1;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss2.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    boss2fsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    boss2fsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    boss2fsmmethod.SetState("Slash 3");
                                }
                                ///////
                                if (i == 0)
                                {
                                    size = 1.3f;
                                }
                                if (i == 1 || i == 2)
                                {
                                    size = 1;
                                }
                                if (i >= 3)
                                {
                                    size = 1 / 1.3f;
                                }
                                if (deltax == 0)
                                {
                                    if (deltay > 0)
                                    {
                                        Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 90, 25, 0, "long", size, false);
                                    }
                                    if (deltay < 0)
                                    {
                                        Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 270, 25, 0, "long", size, false);
                                    }
                                    if (deltay == 0)
                                    {
                                        Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", size, false);
                                    }
                                }
                                if (deltax != 0)
                                {
                                    if (deltay == 0)
                                    {
                                        if (deltax > 0)
                                        {
                                            deltay = 0;
                                        }
                                        if (deltax < 0)
                                        {
                                            deltay = -0.01f;
                                        }
                                    }
                                    Boss2.GetComponent<BeamShoot>().BeamBorn(bp, (Mathf.Atan2(deltay, deltax)) * Mathf.Rad2Deg, 25, 0, "long", size, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                ///////////////////////
                StartCoroutine(Begin(0f));
                IEnumerator Begin(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(60, 10.5f, 0));
                    }
                }
                StartCoroutine(later(0.3f));
                IEnumerator later(float delaime)
                {
                    yield return new WaitForSeconds(delaime);
                    StartCoroutine(DelayedAction2(0f));
                    IEnumerator DelayedAction2(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(60, 10.5f, 0));
                        StartCoroutine(DelayedAction(0.05f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<Slash>().slash(new Vector3(60, 67, 0));
                        }
                    }
                    StartCoroutine(DelayedAction4(0f));
                    IEnumerator DelayedAction4(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<BeamShoot>().scattering(4, "L&R", 1, new Vector3(60, 10.5f, 0), 1.5f);
                    }
                    StartCoroutine(DelayedAction3(0.3f));
                    IEnumerator DelayedAction3(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(34, 17, 0));
                        StartCoroutine(DelayedAction5(0f));
                        StartCoroutine(DelayedAction(0.05f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<Slash>().slash(new Vector3(60, 67, 0));
                        }
                    }
                    IEnumerator DelayedAction5(float delaytime)
                    {
                        Boss.GetComponent<BeamShoot>().scattering(4, "L&R", 1, new Vector3(34, 17, 0), 1.5f);
                        yield return new WaitForSeconds(delaytime);
                    }
                    StartCoroutine(DelayedAction6(1f));
                    IEnumerator DelayedAction6(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 18, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                        StartCoroutine(stop(0.02f));
                        StartCoroutine(start(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActions(0.7f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5f, 0), 180, 25, 1, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.2f, 0), 180, 25, 0.7f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 5.2f, 0), 180, 25, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(DelayedAction7(1.8f));
                    IEnumerator DelayedAction7(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Jumping>().jump2(new Vector3(61, 13, 0));
                        StartCoroutine(DelayedAction(0.2f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActions(0.7f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 9.5f, 0), 180, 25, 1, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.5f, 0), 180, 25, 0.7f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 9.5f, 0), 180, 25, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(DelayedAction8(2.6f));
                    IEnumerator DelayedAction8(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Jumping>().jump2(new Vector3(60, 13, 0));
                        StartCoroutine(DelayedAction(0.2f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Stomp Antic");
                            anim.ClipFps *= 2;
                        }
                        StartCoroutine(DelayedActions(0.7f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 9.5f, 0), 180, 25, 1, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.5f, 0), 180, 25, 0.7f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 9.5f, 0), 180, 25, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                        StartCoroutine(Delayed(0.8f));
                        IEnumerator Delayed(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<Jumping>().jump2(new Vector3(62, 15, 0));
                        }
                        StartCoroutine(Delay(1.2f));
                        IEnumerator Delay(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<Slash>().slash(new Vector3(62, 15, 0));
                        }
                    }
                    StartCoroutine(DelayedAction9(4f));
                    IEnumerator DelayedAction9(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 4, 10.5f, 0));
                        StartCoroutine(DelayedActions(0.2f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Slash1 Antic");
                            anim.ClipFps *= 1.5f;
                        }
                        StartCoroutine(DelayedAction(0.2f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Slash 1");
                        }
                    }
                    StartCoroutine(DelayedAction2(5f));
                    StartCoroutine(DelayedAction4(5f));
                    StartCoroutine(Boss2DelayedAction(5f));
                    IEnumerator Boss2DelayedAction(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 17, 0));
                        StartCoroutine(Boss2DelayedAction2(0f));
                        StartCoroutine(DelayedAction(0.05f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss2.GetComponent<Slash>().slash(new Vector3(60, 67, 0));
                        }
                    }
                    IEnumerator Boss2DelayedAction2(float delaytime)
                    {
                        Boss2.GetComponent<BeamShoot>().scattering(4, "L&R", 1, new Vector3(32, 17, 0), 1.5f);
                        yield return new WaitForSeconds(delaytime);
                    }
                    StartCoroutine(DelayedAction6y(6f));
                    IEnumerator DelayedAction6y(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 18, 0));
                        StartCoroutine(stop(0.02f));
                        StartCoroutine(start(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActions(0.7f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 9.7f, 0), 0, 15, 1.5f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 15, 1f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 9.7f, 0), 0, 15, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(Boss2DelayedAction0(6f));
                    IEnumerator Boss2DelayedAction0(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        boss2fsmmethod.SetState("Intro 6");
                    }
                    StartCoroutine(Boss2DelayedAction6(6f));
                    IEnumerator Boss2DelayedAction6(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 18, 0));
                        StartCoroutine(stop2(0.02f));
                        StartCoroutine(start2(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            boss2fsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActions(0.7f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 9.5f, 0), 180, 15, 1.5f, "common", 1.6f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.5f, 0), 180, 15, 1f, "common", 1.4f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 9.5f, 0), 180, 15, 0.5f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(DelayedAction14(6.8f));
                    IEnumerator DelayedAction14(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        bossfsmmethod.SetState("Slash1 Antic");
                        Boss.GetComponent<Jumping>().jump2(new Vector3(34, 13, 0));
                        StartCoroutine(DelayedAction(0.2f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActions(0.7f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.4f, 0), 0, 15, 1.2f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.4f, 0), 0, 15, 0.9f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.4f, 0), 0, 15, 0.6f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(DelayedAction15(7.6f));
                    IEnumerator DelayedAction15(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Jumping>().jump2(new Vector3(30, 14, 0));
                        StartCoroutine(DelayedAction(0.2f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            bossfsmmethod.SetState("Stomp Antic");
                            StartCoroutine(stop(0.06f));
                            StartCoroutine(start(0.2f));
                        }
                        StartCoroutine(DelayedActions(0.76f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 15, 1.2f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 15, 0.9f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 15, 0.6f, "common", 1.2f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.4f, 0), 0, 10.5f, 1.2f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.4f, 0), 0, 10.5f, 0.9f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.4f, 0), 0, 10.5f, 0.6f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(Boss2DelayedAction14(6.8f));
                    IEnumerator Boss2DelayedAction14(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Jumping>().jump2(new Vector3(60, 13, 0));
                        StartCoroutine(DelayedAction(0.2f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            boss2fsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActions(0.7f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5f, 0), 180, 15, 1.2f, "common", 1.6f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5.2f, 0), 180, 15, 0.9f, "common", 1.4f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5.2f, 0), 180, 15, 0.6f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(Boss2DelayedAction15(7.6f));
                    IEnumerator Boss2DelayedAction15(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Jumping>().jump2(new Vector3(64, 14, 0));
                        StartCoroutine(DelayedAction(0.2f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            boss2fsmmethod.SetState("Stomp Antic");
                            StartCoroutine(stop(0.06f));
                            StartCoroutine(start(0.2f));
                        }
                        StartCoroutine(DelayedActions(0.76f));
                        IEnumerator DelayedActions(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.5f, 0), 180, 15, 0.6f, "common", 1.6f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.5f, 0), 180, 15, 0.9f, "common", 1.4f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.5f, 0), 180, 15, 1.2f, "common", 1.2f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5f, 0), 180, 12, 1.2f, "common", 1.6f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5.2f, 0), 180, 12, 0.9f, "common", 1.4f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5.2f, 0), 180, 12, 0.6f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                    StartCoroutine(DelayedAction16(8.8f));
                    IEnumerator DelayedAction16(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Jumping>().jump2(new Vector3(34, 15, 0));
                        StartCoroutine(Delayed_Action(0.2f));
                    }
                    StartCoroutine(Boss2DelayedAction16(8.8f));
                    IEnumerator Boss2DelayedAction16(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Jumping>().jump2(new Vector3(58, 15, 0));
                        StartCoroutine(Boss2Delayed_Action(0.2f));
                    }
                    StartCoroutine(Delayed_Action(10.3f));
                    StartCoroutine(Delayed_Action(11.6f));
                    StartCoroutine(Boss2Delayed_Action(10.3f));
                    StartCoroutine(Boss2Delayed_Action(11.6f));
                    StartCoroutine(DelayedAction17(12.8f));
                    IEnumerator DelayedAction17(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss.GetComponent<Slash>().slash(new Vector3(35, 10.5f, 0));
                    }
                    StartCoroutine(Boss2DelayedAction17(12.8f));
                    IEnumerator Boss2DelayedAction17(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        Boss2.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction18(13.2f));
                    IEnumerator DelayedAction18(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        bossfsmmethod.SetState("Dash Antic");
                    }
                    StartCoroutine(Boss2DelayedAction18(13.2f));
                    IEnumerator Boss2DelayedAction18(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        boss2fsmmethod.SetState("Dash Antic");
                        anim2.ClipFps /= 2f;
                    }
                    StartCoroutine(DelayedAction19(14.5f));
                    IEnumerator DelayedAction19(float delaytime)
                    {
                        yield return new WaitForSeconds(delaytime);
                        bossfsmmethod.SetState("Set Idle Time");
                        Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                        StartCoroutine(DelayedAction(0.05f));
                        IEnumerator DelayedAction(float delayt)
                        {
                            yield return new WaitForSeconds(delayt);
                            Boss2.GetComponent<Slash>().slash(new Vector3(64, 64, 0));
                        }
                    }
                }
            }
            public void Method14()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(64, 14, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.2f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().scattering(3, "L", 5, Boss.transform.position, 1.5f);
                }
                StartCoroutine(DelayedAction4(2.2f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(64, 14, 0));
                    StartCoroutine(DelayedAction_1(0.05f));
                    IEnumerator DelayedAction_1(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 5, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction_(0.2f));
                    IEnumerator DelayedAction_(float delayt)
                    {
                        bossfsmmethod.SetState("Slash1 Antic");
                        yield return new WaitForSeconds(delayt);
                        anim.ClipFps /= 1.5f;
                    }
                }
                StartCoroutine(DelayedAction5(2.95f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 5, 17, 0));
                        StartCoroutine(DelayedA(0.25f));
                        IEnumerator DelayedA(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Slash1 Antic");
                        }
                        StartCoroutine(DelayedActions(0.3f));
                        IEnumerator DelayedActions(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DA(0.7f));
                        IEnumerator DA(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.5f, 0), 180, 15, 1.2f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.5f, 0), 180, 15, 0.9f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.5f, 0), 180, 15, 0.6f, "common", 1.2f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 0.5f, 5f, 0), 180, 15, 0.9f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.2f, 0), 180, 15, 1.4f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 0.5f, 5.2f, 0), 180, 15, 1.9f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(DelayedAction_2(3.9f));
                IEnumerator DelayedAction_2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(60, 14, 0));
                    }
                }
                StartCoroutine(DelayedAction3(4.1f));
                StartCoroutine(DelayedAction6(6.15f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 6, 17, 0));
                        StartCoroutine(DelayedActio(0.2f));
                        IEnumerator DelayedActio(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Slash1 Antic");
                        }
                        StartCoroutine(DelayedActions(0.3f));
                        IEnumerator DelayedActions(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DA(0.7f));
                        IEnumerator DA(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 10, 1.7f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 10, 1.2f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 10, 0.7f, "common", 1.2f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 0.5f, 5.4f, 0), 0, 15, 1.4f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 5.4f, 0), 0, 15, 1.4f, "common", 1.1f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 0.5f, 5.4f, 0), 0, 15, 0.8f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(DelayedAction7(7.2f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(34, 18, 0));
                    }
                }
                StartCoroutine(DelayedAction9(7.4f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                }
                StartCoroutine(Boss2DelayedAction9(7.4f));
                IEnumerator Boss2DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(new Vector3(32, 14, 0));
                }
                StartCoroutine(DelayedAction8(7.7f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(Boss2DelayedAction8(7.6f));
                IEnumerator Boss2DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<BeamShoot>().scattering(3, "R", 5, new Vector3(32, 14, 0), 1.5f);
                }
                StartCoroutine(DelayedAction10(9.8f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(Boss2DelayedAction10(9.3f));
                IEnumerator Boss2DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(new Vector3(32, 14, 0));
                    StartCoroutine(Boss2DelayedAction(0.05f));
                    IEnumerator Boss2DelayedAction(float delaytim)
                    {
                        yield return new WaitForSeconds(delaytim);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 14, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction11(9.5f));
                IEnumerator Boss2DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<BeamShoot>().scattering(3, "L", 5, new Vector3(62, 14, 0), 1.5f);
                }
                StartCoroutine(Boss2DelayedAction12(11.2f));
                IEnumerator Boss2DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(58, 60, 0));
                        boss2fsmmethod.SetState("Recover");
                    }
                }
                StartCoroutine(DelayedAction11(11.3f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method15()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 16, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.3f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(ReapeatAction(15));
                    IEnumerator ReapeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            if (i % 3 == 0)
                            {
                                bossfsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                bossfsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                bossfsmmethod.SetState("Slash 3");
                            }
                            if (i <= 7)
                            {
                                Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 110 + i * 20, 15, 1f, "long", 1.5f, true);
                            }
                            if (i > 7)
                            {
                                Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 390 - i * 20, 15, 1f, "long", 1.5f, true);
                            }
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(DelayedAction4(2.5f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Jumping>().jump2(new Vector3(58, 7, 0));
                }
                StartCoroutine(Boss2DelayedAction4(2.5f));
                IEnumerator Boss2DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(new Vector3(32, 16, 0));
                }
                StartCoroutine(DelayedAction5(2.8f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 1.5f;
                }
                StartCoroutine(Boss2DelayedAction5(2.8f));
                IEnumerator Boss2DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(ReapeatAction(15));
                    IEnumerator ReapeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            if (i % 3 == 0)
                            {
                                boss2fsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                boss2fsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                boss2fsmmethod.SetState("Slash 3");
                            }
                            if (i <= 7)
                            {
                                Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, 70 - i * 20, 15, 1f, "long", 1.5f, true);
                            }
                            if (i > 7)
                            {
                                Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, -210 + i * 20, 15, 1f, "long", 1.5f, true);
                            }
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(DelayedAction6(4f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 60, 0));
                    }
                }
                StartCoroutine(DelayedAction7(5f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(58, 16, 0));
                }
                StartCoroutine(Boss2DelayedAction7(5f));
                IEnumerator Boss2DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(34, 68, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction_7(5.8f));
                IEnumerator Boss2DelayedAction_7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(new Vector3(32, 6, 0));
                }
                StartCoroutine(DelayedAction9(6.2f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(ReapeatAction(7));
                    IEnumerator ReapeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            if (i % 3 == 0)
                            {
                                bossfsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                bossfsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                bossfsmmethod.SetState("Slash 3");
                            }
                            Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 160 + i * 20, 15, 1.5f, "long", 1.5f, true);
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction9(6.2f));
                IEnumerator Boss2DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(ReapeatAction(7));
                    IEnumerator ReapeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            if (i % 3 == 0)
                            {
                                boss2fsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                boss2fsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                boss2fsmmethod.SetState("Slash 3");
                            }
                            Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, -20 + i * 20, 15, 1.5f, "long", 1.5f, true);
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(DelayedAction8(7.8f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 8, 10, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                    }
                    StartCoroutine(DelayedActions(0.3f));
                    IEnumerator DelayedActions(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        bossfsmmethod.SetState("Stomp Antic");
                    }
                    StartCoroutine(DA(0.7f));
                    IEnumerator DA(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 9.5f, 0), 180, 15, 1.5f, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.5f, 0), 180, 15, 1.3f, "common", 1.4f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 1, 9.5f, 0), 180, 15, 1.1f, "common", 1.2f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x + 2, 9.5f, 0), 180, 15, 0.9f, "common", 1f, true);
                        ScreenShake.Shake();

                    }
                }
                StartCoroutine(Boss2DelayedAction8(7.8f));
                IEnumerator Boss2DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 8, 10, 0));
                        boss2fsmmethod.SetState("Slash1 Antic");
                    }
                    StartCoroutine(DelayedActions(0.3f));
                    IEnumerator DelayedActions(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        boss2fsmmethod.SetState("Stomp Antic");
                    }
                    StartCoroutine(DA(0.7f));
                    IEnumerator DA(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 5.4f, 0), 0, 15, 1.5f, "common", 1.6f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5.4f, 0), 0, 15, 1.3f, "common", 1.4f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 5.4f, 0), 0, 15, 1.1f, "common", 1.2f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 2, 5.4f, 0), 0, 15, 0.9f, "common", 1f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction10(9.5f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction_10(0.05f));
                    IEnumerator DelayedAction_10(float delaytim)
                    {
                        yield return new WaitForSeconds(delaytim);
                        Boss.GetComponent<Slash>().slash(new Vector3(60, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction_10_2(0.3f));
                    IEnumerator DelayedAction_10_2(float delaytim)
                    {
                        yield return new WaitForSeconds(delaytim);
                        bossfsmmethod.SetState("Dash Antic");
                        anim.ClipFps /= 2;
                        StartCoroutine(DelayedAction(1.8f));
                        IEnumerator DelayedAction(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Dash Antic");
                            anim.ClipFps *= 3;
                        }
                    }
                }
                StartCoroutine(DelayedAction11(14f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delaytim)
                    {
                        yield return new WaitForSeconds(delaytim);
                        Boss.GetComponent<Slash>().slash(new Vector3(34, 60, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction10(9.5f));
                IEnumerator Boss2DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Jumping>().jump2(new Vector3(30, 10, 0));
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        boss2fsmmethod.SetState("Slash1 Antic");
                    }
                    StartCoroutine(DelayedActions(0.35f));
                    IEnumerator DelayedActions(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        boss2fsmmethod.SetState("Stomp Antic");
                    }
                    StartCoroutine(DA(0.7f));
                    IEnumerator DA(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 9.7f, 0), 0, 15, 1.5f, "common", 1.6f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.7f, 0), 0, 15, 1.3f, "common", 1.4f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 9.7f, 0), 0, 15, 1.1f, "common", 1.2f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 2, 9.7f, 0), 0, 15, 0.9f, "common", 1f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(Boss2DelayedAction11(8.5f));
                IEnumerator Boss2DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(4));
                    IEnumerator ReapeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            StartCoroutine(Boss2DelayedAction10(0f));
                            yield return new WaitForSeconds(1f);
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction12(12.5f));
                IEnumerator Boss2DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction_10(0.05f));
                    IEnumerator DelayedAction_10(float delaytim)
                    {
                        yield return new WaitForSeconds(delaytim);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction_10_2(0.3f));
                    IEnumerator DelayedAction_10_2(float delaytim)
                    {
                        yield return new WaitForSeconds(delaytim);
                        boss2fsmmethod.SetState("Dash Antic");
                        anim2.ClipFps /= 2;
                    }
                }
                StartCoroutine(Boss2DelayedAction13(14.5f));
                IEnumerator Boss2DelayedAction13(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(58, 64, 0));
                    }
                }
                StartCoroutine(DelayedAction12(14f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
            /// <P3技能组>
            
            public void Method21()
            {
                ///////////////////////
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                ///////////////////////
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 4;
                }
                StartCoroutine(DelayedAction4(1.5f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(80, 66f, 0));
                    }
                }
                StartCoroutine(DelayedAction5(1.85f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(12));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(2f);
                        for (int i = 0; i < times; i++)
                        {
                            DarkEffect.Dark(4.6f);
                            if (i < 5)
                            {
                                Boss.GetComponent<Sew>().dominate(0, new Vector3(40, 21 - 4.2f * i, 0), 5.6f);
                            }
                            if (i >= 5)
                            {
                                Boss.GetComponent<Sew>().dominate(45, new Vector3(3+6f*i, 18, 0), 5.6f);
                            }
                            yield return new WaitForSeconds(0.2f);
                        }
                    }
                }
                StartCoroutine(DelayedAction5_1(5f));
                IEnumerator DelayedAction5_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(69, 9.7f, 0), 180, 15, 1, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(71, 9.7f, 0), 180, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(73, 9.7f, 0), 180, 15, 1, "common", 1.4f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(74, 6.0f, 0), 180, 15, 1, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(76, 6.0f, 0), 180, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(78, 6.0f, 0), 180, 15, 1, "common", 1.4f, true);
                    /////
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(26, 18.8f, 0), 0, 15, 1, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(24, 18.8f, 0), 0, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(22, 18.8f, 0), 0, 15, 1, "common", 1.4f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(18, 15.3f, 0), 0, 15, 1, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(16, 15.3f, 0), 0, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(14, 15.3f, 0), 0, 15, 1, "common", 1.4f, true);
                    ScreenShake.Shake();
                    StartCoroutine(DelayedAction(0.8f));
                    IEnumerator DelayedAction(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(29, 0f, 0), 45, 15, 1, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(27, -2f, 0), 45, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(25, -4f, 0), 45, 15, 1, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                    StartCoroutine(DelayedActionses(1.6f));
                    IEnumerator DelayedActionses(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(60, 20f, 0), 225, 15, 1, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(62, 22f, 0), 225, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(64, 24f, 0), 225, 15, 1, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction5_2(8f));
                IEnumerator DelayedAction5_2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 10;
                }
                StartCoroutine(DelayedAction5_3(8.5f));
                IEnumerator DelayedAction5_3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction5_4(9f));
                IEnumerator DelayedAction5_4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 4, 10.5f, 0));
                    }
                    StartCoroutine(DelayedAction_(0.1f));
                    IEnumerator DelayedAction_(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction6(9.5f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x+4,10.5f,0));
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 3;
                }
                StartCoroutine(DelayedAction9(10.5f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1");
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 180, 0,0, "Wait", 3, false);
                }
                StartCoroutine(DelayedAction10(11.4f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                }
                StartCoroutine(DelayedAction11(11.9f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction12(13f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method22()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                ///////////////////////
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 4;
                }
                StartCoroutine(DelayedAction4(1.5f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 60f, 0));
                    }
                }
                StartCoroutine(DelayedAction5(1.85f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(12));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(2f);
                        for (int i = times; i > 0; i--)
                        {
                            DarkEffect.Dark(4.6f);
                            if (i < 5)
                            {
                                Boss.GetComponent<Sew>().dominate(0, new Vector3(40, 21 - 4.2f * i, 0), 5.6f);
                            }
                            if (i >= 5)
                            {
                                Boss.GetComponent<Sew>().dominate(135, new Vector3(-19 + 6f * i, 18, 0), 5.6f);
                            }
                            yield return new WaitForSeconds(0.2f);
                        }
                    }
                }
                StartCoroutine(DelayedAction5_1(5f));
                IEnumerator DelayedAction5_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(28.3f, 20f, 0), 315, 15, 1, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(26.3f, 22f, 0), 315, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(24.3f, 24f, 0), 315, 15, 1, "common", 1.4f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(24, 20f, 0), 315, 20, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(22, 22f, 0), 315, 20, 2, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(20, 24f, 0), 315, 20, 2, "common", 1.4f, true);
                    /////
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(54.5f, 0f, 0), 135, 15, 1, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(56.5f, -2f, 0), 135, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58.5f, -4f, 0), 135, 15, 1, "common", 1.4f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58.9f, 0f, 0), 135, 20, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(60.9f, -2f, 0), 135, 20, 2, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(62.9f, -4f, 0), 135, 20, 2, "common", 1.4f, true);
                    ScreenShake.Shake();
                    StartCoroutine(DelayedAction(0.8f));
                    IEnumerator DelayedAction(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(28, 11.1f, 0), 0, 15, 1, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(26, 11.1f, 0), 0, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(24, 11.1f, 0), 0, 15, 1, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                    StartCoroutine(DelayedActionses(1.6f));
                    IEnumerator DelayedActionses(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(68, 5.5f, 0), 180, 15, 1, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(70, 5.5f, 0), 180, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(72, 5.5f, 0), 180, 15, 1, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction6(10f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 7f, 0));
                    }
                }
                StartCoroutine(DelayedAction7(10.5f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 1.5f;
                }
                StartCoroutine(Boss2DelayedAction9(11f));
                IEnumerator Boss2DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x-7, 15, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction10(11.3f));
                IEnumerator Boss2DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                }
                StartCoroutine(Boss2DelayedAction11(11.8f));
                IEnumerator Boss2DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1");
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, 0, 0, 0, "Wait", 3, false);
                }
                StartCoroutine(Boss2DelayedAction12(12.1f));
                IEnumerator Boss2DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x + 7, 10, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction13(12.4f));
                IEnumerator Boss2DelayedAction13(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                }
                StartCoroutine(Boss2DelayedAction14(12.9f));
                IEnumerator Boss2DelayedAction14(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1");
                    Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, 180, 0, 0, "Wait", 3, false);
                }
                StartCoroutine(Boss2DelayedAction15(13.2f));
                IEnumerator Boss2DelayedAction15(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 67, 0));
                        boss2fsmmethod.SetState("Recover");
                    }
                }
                StartCoroutine(DelayedAction9(12.5f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(Hero.transform.position.x - 7, 5, 0));
                    }
                }
                StartCoroutine(DelayedAction10(12.8f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction11(14f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1");
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 0, 0, 0, "Wait", 3, false);
                }
                StartCoroutine(DelayedAction12(14.5f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58,10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction8(15.0f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method23()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                ///////////////////////
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(30, 10.5f, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                    }
                }
                StartCoroutine(Boss2DelayedAction3(0.4f));
                IEnumerator Boss2DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(58, 15f, 0));
                        boss2fsmmethod.SetState("Slash1 Antic");
                    }
                }
                StartCoroutine(DelayedAction4(0.7f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(RepeatAction(16));
                    IEnumerator RepeatAction(int times)
                    {
                        for (int i = 4,j=0; i < times+4; i++)
                        {
                            if (i % 3 == 0)
                            {
                                bossfsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                bossfsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                bossfsmmethod.SetState("Slash 3");
                            }
                            if (i % 6 == 0) { j++; }
                            if (j % 2 == 0)
                            {
                                Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 22.5f - (i % 6) * 9, 15, 1, "long", 1.2f, false);
                            }
                            if (j % 2 == 1)
                            {
                                Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, -22.5f + (i % 6) * 9, 15, 1, "long", 1.2f, false);
                            }
                            yield return new WaitForSeconds(0.2f);
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction4(0.7f));
                IEnumerator Boss2DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(RepeatAction(3));
                    IEnumerator RepeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            if (i % 3 == 0)
                            {
                                boss2fsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                boss2fsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                boss2fsmmethod.SetState("Slash 3");
                            }
                            if (i % 2 == 0)
                            {
                                Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, 175, 10, 2, "common", 3, false);
                            }
                            if (i % 2 == 1)
                            {
                                Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, 190, 10, 2, "common", 3, false);
                            }
                            yield return new WaitForSeconds(0.6f);
                        }
                    }
                }
                StartCoroutine(DelayedAction5(4f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(Boss2DelayedAction5(4f));
                IEnumerator Boss2DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(34, 68, 0));
                        boss2fsmmethod.SetState("Recover");
                    }
                }
                StartCoroutine(DelayedAction6(5.5f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2f;
                }
                StartCoroutine(DelayedAction7(7f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction8(7.3f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(12));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(2f);
                        for (int i = times; i > 0; i--)
                        {
                            DarkEffect.Dark(4.6f);
                            if (i%2==0)
                            {
                                Boss.GetComponent<Sew>().dominate(0, new Vector3(40, -3 + 2.1f * i, 0), 5.6f);
                            }
                            if (i%2==1)
                            {
                                Boss.GetComponent<Sew>().dominate(90, new Vector3(28 + 3f * i, 18, 0), 5.6f);
                            }
                            yield return new WaitForSeconds(0.2f);
                        }
                    }
                }
                StartCoroutine(DelayedAction8_1(10.5f));
                IEnumerator DelayedAction8_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(66f, 15.6f, 0), 180, 15, 1, "common", 1.4f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(68f, 15.6f, 0), 180, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(70f, 15.6f, 0), 180, 15, 1, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(72f, 15.6f, 0), 180, 15, 1, "common", 1.5f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(74f, 15.6f, 0), 180, 15, 1, "common", 1.4f, true);
                    /////
                    ScreenShake.Shake();
                    StartCoroutine(DelayedAction(0.5f));
                    IEnumerator DelayedAction(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(20f, 12.3f, 0), 0, 15, 1, "common", 1.4f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(22f, 12.3f, 0), 0, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(24f, 12.3f, 0), 0, 15, 1, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(26f, 12.3f, 0), 0, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(28f, 12.3f, 0), 0, 15, 1, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                    StartCoroutine(DelayedActionses(1f));
                    IEnumerator DelayedActionses(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(66f, 6.9f, 0), 180, 15, 1, "common", 1.4f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(68f, 6.9f, 0), 180, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(70f, 6.9f, 0), 180, 15, 1, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(72f, 6.9f, 0), 180, 15, 1, "common", 1.5f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(74f, 6.9f, 0), 180, 15, 1, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction9(15.5f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction10(16f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 1.5f;
                }
                StartCoroutine(DelayedAction11(17.5f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 1.5f;
                }
                StartCoroutine(DelayedAction12(19f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method24()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                ///////////////////////
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(30, 15f, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                    }
                }
                StartCoroutine(Boss2DelayedAction3(0.4f));
                IEnumerator Boss2DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                        boss2fsmmethod.SetState("Slash1 Antic");
                    }
                }
                StartCoroutine(DelayedAction4(0.7f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(RepeatAction(16));
                    IEnumerator RepeatAction(int times)
                    {
                        for (int i = 4, j = 0; i < times + 4; i++)
                        {
                            if (i % 3 == 0)
                            {
                                bossfsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                bossfsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                bossfsmmethod.SetState("Slash 3");
                            }
                            if (i % 6 == 0) { j++; }
                            if (j % 2 == 0)
                            {
                                Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 22.5f - (i % 6) * 9, 15, 1, "long", 1.2f, false);
                            }
                            if (j % 2 == 1)
                            {
                                Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, -22.5f + (i % 6) * 9, 15, 1, "long", 1.2f, false);
                            }
                            yield return new WaitForSeconds(0.2f);
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction4(0.7f));
                IEnumerator Boss2DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(RepeatAction(3));
                    IEnumerator RepeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            if (i % 3 == 0)
                            {
                                boss2fsmmethod.SetState("Slash1");
                            }
                            if (i % 3 == 1)
                            {
                                boss2fsmmethod.SetState("Slash 2");
                            }
                            if (i % 3 == 2)
                            {
                                boss2fsmmethod.SetState("Slash 3");
                            }
                            if (i % 2 == 0)
                            {
                                Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, 170, 10, 2, "common", 3, false);
                            }
                            if (i % 2 == 1)
                            {
                                Boss2.GetComponent<BeamShoot>().BeamBorn(Boss2.transform.position, 185, 10, 2, "common", 3, false);
                            }
                            yield return new WaitForSeconds(0.6f);
                        }
                    }
                }
                StartCoroutine(DelayedAction4_1(4f));
                IEnumerator DelayedAction4_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction5(4.3f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(Boss2DelayedAction5(4f));
                IEnumerator Boss2DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 6f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction6(4.3f));
                IEnumerator Boss2DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(Boss2DelayedAction8(5.5f));
                IEnumerator Boss2DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(34, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction8(5.5f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(34, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction6(6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(18));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(3f);
                        for (int i =0; i < times; i++)
                        {
                            Boss.GetComponent<Sew>().dominate(160-20*i, new Vector3(48, 5.5f, 0) + new Vector3(Mathf.Cos((90 - 20 * i)*Mathf.PI/180),Mathf.Sin((90-20*i) * Mathf.PI / 180),0)*5, 1f);
                            yield return new WaitForSeconds(0.04f);
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction5(7.2f));
                StartCoroutine(Boss2DelayedAction6(7.5f));
                StartCoroutine(Boss2DelayedAction8(8.6f));
                StartCoroutine(DelayedAction6_2(7.5f));
                IEnumerator DelayedAction6_2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(18));
                    IEnumerator ReapeatAction(int times)
                    {
                        for (int i = 0; i < times; i++)
                        {
                            Boss.GetComponent<Sew>().dominate(160 - 20 * i, new Vector3(48, 12, 0) + new Vector3(Mathf.Cos((90 - 20 * i) * Mathf.PI / 180), Mathf.Sin((90 - 20 * i) * Mathf.PI / 180), 0) * 5, 1f);
                            yield return new WaitForSeconds(0.04f);
                        }
                    }
                }
                StartCoroutine(DelayedAction9(8.7f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }                
                StartCoroutine(DelayedAction10(9.0f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                    anim.ClipFps /= 1.5f;
                }
                StartCoroutine(DelayedAction11(10.5f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.transform.position += new Vector3(0, 0.2f, 0);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction12(11.9f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction13(12.3f));
                IEnumerator DelayedAction13(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method25()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                IEnumerator stop2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Stop();
                }
                IEnumerator start2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Play();
                }
                ///////////////////////
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 15f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction2(0f));
                IEnumerator Boss2DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss.transform.position.y;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 200, 25, 0, "long", 2, false);
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction3(0.4f));
                IEnumerator Boss2DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss2.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss2.transform.position.y;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss2.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    boss2fsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    boss2fsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    boss2fsmmethod.SetState("Slash 3");
                                }
                                Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", 2, false);
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction4(1.5f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 6f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction4(1.5f));
                IEnumerator Boss2DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 6f, 0));
                    }
                }
                StartCoroutine(DelayedAction4_1(2f));
                IEnumerator DelayedAction4_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss.transform.position.y;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 160, 25, 0, "long", 2, false);
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction4_1(2f));
                IEnumerator Boss2DelayedAction4_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        float deltax = Hero.transform.position.x - Boss2.transform.position.x - 1;
                        float deltay = Hero.transform.position.y - Boss2.transform.position.y;
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss2.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    boss2fsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    boss2fsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    boss2fsmmethod.SetState("Slash 3");
                                }
                                Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", 2, false);
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction5(3f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction5(3f));
                IEnumerator Boss2DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction6(3.3f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method26()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                IEnumerator stop2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Stop();
                }
                IEnumerator start2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Play();
                }
                ///////////////////////
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 15f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction2(0f));
                IEnumerator Boss2DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                if(i%2==0)
                                {
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 182.5f, 25, 0, "long", 2, false);
                                }
                                if (i % 2 == 1)
                                {
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 177.5f, 25, 0, "long", 2, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction3(0.4f));
                IEnumerator Boss2DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss2.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    boss2fsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    boss2fsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    boss2fsmmethod.SetState("Slash 3");
                                }
                                if (i % 2 == 0)
                                {
                                    Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 2.5f, 25, 0, "long", 2, false);
                                }
                                if (i % 2 == 1)
                                {
                                    Boss2.GetComponent<BeamShoot>().BeamBorn(bp, 357.5f, 25, 0, "long", 2, false);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction4(1.2f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction4(1.5f));
                IEnumerator Boss2DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction4_1(1.5f));
                IEnumerator DelayedAction4_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction5(2.5f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction6(3.5f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 3; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 2.5f, 15, 1, "long", 1.4f, false);
                                }
                                if (i == 1)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 10f, 15, 1, "long", 1.3f, false);
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, -10f, 15, 1, "long", 1.3f, false);
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp-new Vector3(2,0,0), -2f, 15, 1, "long", 1.2f, false);
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 2.5f, 15, 1, "long", 1.4f, false);
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp - new Vector3(2, 0, 0), 3f, 15, 1, "long", 1.2f, false);
                                }                               
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction7(4.5f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(7,0,0)+Hero.transform.position);
                    }
                }
                StartCoroutine(DelayedAction8(5f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction9(6f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash 2");
                    Boss.GetComponent<BeamShoot>().BeamBorn(Boss.transform.position, 180, 0, 0, "Wait", 3, false);
                }
                StartCoroutine(DelayedAction10(7f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62,11f,0));
                    }
                }
                StartCoroutine(DelayedAction11(7.5f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction11(8.5f));
                StartCoroutine(DelayedAction12(9.5f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method27()
            {
                ///////////////////////
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                
                ///////////////////////
                StartCoroutine(DelayedAction3(0f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 4;
                }
                StartCoroutine(DelayedAction4(1.1f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(80, 66f, 0));
                    }
                }
                StartCoroutine(DelayedAction5(1.45f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(9));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(2.5f);
                        for (int i = 0; i < times; i++)
                        {   
                            Boss.GetComponent<Sew>().dominate(20*(i+1), new Vector3(58, 9, 0), 3.5f);
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(DelayedAction5_Follow(1.75f));
                IEnumerator DelayedAction5_Follow(float delaytime)
                {
                    int nb = 0;
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(DelayedAction5_1(0f));
                    IEnumerator DelayedAction5_1(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 10, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 20, 20 * nb + 180, 15, 1, "common", 1.6f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 10, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 22, 20 * nb + 180, 15, 1, "common", 1.5f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 10, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 24, 20 * nb + 180, 15, 1, "common", 1.4f, false);
                        ScreenShake.Shake();
                        nb += 2;
                    }
                    StartCoroutine(DelayedAction5_2(0.3f));
                    IEnumerator DelayedAction5_2(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(57, 10.5f, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 20, 20 * nb + 180, 15, 1, "common", 1.6f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(57, 10.5f, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 22, 20 * nb + 180, 15, 1, "common", 1.5f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(57, 10.5f, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 24, 20 * nb + 180, 15, 1, "common", 1.4f, false);
                        ScreenShake.Shake();
                        nb += 2;
                    }
                    StartCoroutine(DelayedAction5_3(0.6f));
                    IEnumerator DelayedAction5_3(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(55f, 9, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 20, 20 * nb + 180, 15, 1, "common", 1.6f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(55f, 9, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 22, 20 * nb + 180, 15, 1, "common", 1.5f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(55f, 9, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 24, 20 * nb + 180, 15, 1, "common", 1.4f, false);
                        ScreenShake.Shake();
                        nb += 2;
                    }
                    StartCoroutine(DelayedAction5_4(0.9f));
                    IEnumerator DelayedAction5_4(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(56, 8, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 20, 20 * nb + 180, 15, 1, "common", 1.6f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(56, 8, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 22, 20 * nb + 180, 15, 1, "common", 1.5f, false);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(56, 8, 0) + new Vector3(Mathf.Cos(nb * Mathf.PI / 9), Mathf.Sin(nb * Mathf.PI / 9), 0) * 24, 20 * nb + 180, 15, 1, "common", 1.4f, false);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction6(6.5f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedActions(0.05f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 16, 0));
                        bossfsmmethod.SetState("Slash1 Antic");
                        StartCoroutine(stop(0.02f));
                        StartCoroutine(start(0.28f));
                        StartCoroutine(DelayedAction(0.3f));
                        IEnumerator DelayedAction(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            bossfsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DelayedActionses(0.7f));
                        IEnumerator DelayedActionses(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 15, 1.2f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 15, 0.9f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x, 9.7f, 0), 0, 15, 0.6f, "common", 1.2f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.4f, 0), 0, 10.5f, 1.2f, "common", 1.6f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.4f, 0), 0, 10.5f, 0.9f, "common", 1.4f, true);
                            Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.4f, 0), 0, 10.5f, 0.6f, "common", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(DelayedAction6(7.7f));
                StartCoroutine(DelayedAction7(9.1f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction9(9.6f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction12(10.6f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method28()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                IEnumerator stop2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Stop();
                }
                IEnumerator start2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Play();
                }
                ///////////////////////
                StartCoroutine(DelayedAction3(0f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 4;
                }
                StartCoroutine(DelayedAction4(1.1f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(80, 66f, 0));
                    }
                }
                StartCoroutine(DelayedAction5(1.45f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(9));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(5.5f);
                        for (int i = 0; i < times; i++)
                        {
                            Boss.GetComponent<Sew>().dominate(30 * (i+1), new Vector3(53, 14, 0), 6.5f);
                            Boss.GetComponent<Sew>().dominate(30 * (i+1), new Vector3(43, 5, 0), 6.5f);
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(DelayedAction6(1.5f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(DelayedAction6_1(0f));
                    IEnumerator DelayedAction6_1(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(70, 6.5f, 0), 180, 15f, 1f, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(72, 6.5f, 0), 180, 15f, 1f, "common", 1.4f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(74, 6.5f, 0), 180, 15f, 1f, "common", 1.2f, true);

                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(28, 16f, 0), 0, 15f, 1f, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(26, 16f, 0), 0, 15f, 1f, "common", 1.4f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(24, 16f, 0), 0, 15f, 1f, "common", 1.2f, true);
                        ScreenShake.Shake();
                    }
                    StartCoroutine(DelayedAction6_2(1f));
                    IEnumerator DelayedAction6_2(float dt)
                    {
                        yield return new WaitForSeconds(dt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(14, 10f, 0), 0, 17f, 1f, "common", 2f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(12, 9.9f, 0), 0, 17f, 1f, "common", 1.8f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(10, 9.8f, 0), 0, 17f, 1f, "common", 1.6f, true);

                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(22, 11.1f, 0), 0, 17f, 1f, "common?", 2f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(20, 11.2f, 0), 0, 17f, 1f, "common?", 1.8f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(18, 11.3f, 0), 0, 17f, 1f, "common?", 1.6f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(Boss2DelayedAction6(5.5f));
                IEnumerator Boss2DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(new Vector3(62, 18, 0));
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(stop2(0.02f));
                    StartCoroutine(start2(0.28f));
                    StartCoroutine(DelayedAction(0.3f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        boss2fsmmethod.SetState("Stomp Antic");
                    }
                    StartCoroutine(DelayedActions(0.7f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 9.5f, 0), 180, 15, 1.5f, "common", 1.6f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.5f, 0), 180, 15, 1f, "common", 1.4f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 9.4f, 0), 180, 15, 0.5f, "common", 1.2f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction7(7f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 16, 0));
                    }
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(stop(0.07f));
                    StartCoroutine(start(0.33f));
                    StartCoroutine(DelayedAction_2(0.35f));
                    IEnumerator DelayedAction_2(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        bossfsmmethod.SetState("Stomp Antic");
                    }
                    StartCoroutine(DelayedActions(0.75f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.5f, 0), 0, 10.5f, 1.2f, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.6f, 0), 0, 10.5f, 0.9f, "common", 1.4f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss.transform.position.x - 1, 5.7f, 0), 0, 10.5f, 0.6f, "common", 1.2f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(Boss2DelayedAction7(7.3f));
                IEnumerator Boss2DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction8(8.3f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction12(8.6f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method29()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Stop();
                }
                IEnumerator start(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim.Play();
                }
                ///////////////////////
                StartCoroutine(DelayedAction2(0f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 15f, 0));
                    }
                }
                StartCoroutine(DelayedAction3(0.4f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 225, 25, 0, "long", 2, false);
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 180, 25, 0, "long", 2, false);
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction4(1.5f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction4_1(2f));
                IEnumerator DelayedAction4_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0, 25, 0, "long", 2, false);
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 45, 25, 0, "long", 2, false);
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction5(3.1f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction5_1(3.5f));
                IEnumerator DelayedAction5_1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.1f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0 || i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                }
                                if (i == 1 || i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                }
                                ///////
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 180, 25, 0, "long", 2, false);
                                Boss.GetComponent<BeamShoot>().BeamBorn(bp, 135, 25, 0, "long", 2, false);
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop(0.3f));
                            StartCoroutine(start(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction6(4.6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(58, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction7(5f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction8(6.5f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method30()
            {
                ///////////////////////
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                IEnumerator stop2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Stop();
                }
                IEnumerator start2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    anim2.Play();
                }
                ///////////////////////
                StartCoroutine(Boss2DelayedAction3(0f));
                IEnumerator Boss2DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 18, 0));
                        boss2fsmmethod.SetState("Slash1 Antic");
                    }
                    StartCoroutine(stop2(0.07f));
                    StartCoroutine(start2(0.33f));
                    StartCoroutine(DelayedAction_1(0.35f));
                    IEnumerator DelayedAction_1(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        boss2fsmmethod.SetState("Stomp Antic");
                    }
                    StartCoroutine(DelayedActions(0.75f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 2, 9.5f, 0), 180, 15, 2f, "common", 1.6f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 9.5f, 0), 180, 15, 1.5f, "common", 1.4f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.4f, 0), 180, 15, 1f, "common", 1.2f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 9.5f, 0), 180, 15, 0.5f, "common", 1.6f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 2, 9.5f, 0), 180, 15, 0f, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction3(0f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 16f, 0));
                    }
                }
                StartCoroutine(DelayedAction4(0.5f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.05f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.5f, "long", 1.4f, true);
                                }
                                if (i == 1)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.4f, "long", 1.3f, true);
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.3f, "long", 1.1f, true);
                                }
                                if (i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.2f, "long", 1f, true);
                                }
                                if (i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.1f, "long", 0.8f, true);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction5(1.2f));
                IEnumerator Boss2DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 18, 0));
                    }
                    boss2fsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(stop2(0.07f));
                    StartCoroutine(start2(0.33f));
                    StartCoroutine(DelayedAction_1(0.35f));
                    IEnumerator DelayedAction_1(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        boss2fsmmethod.SetState("Stomp Antic");
                    }
                    StartCoroutine(DelayedActions(0.75f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 2, 5f, 0), 180, 15, 2f, "common", 1.6f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 5.2f, 0), 180, 15, 1.5f, "common", 1.4f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 5.2f, 0), 180, 15, 1f, "common", 1.2f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 5f, 0), 180, 15, 0.5f, "common", 1.6f, true);
                        Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 2, 5.2f, 0), 180, 15, 0f, "common", 1.4f, true);
                        ScreenShake.Shake();
                    }
                }
                StartCoroutine(DelayedAction5(1.1f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(32, 6f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction5_2(2f));
                IEnumerator Boss2DelayedAction5_2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(32, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction6(1.5f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.05f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position;
                                if (i == 0)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.5f, "long", 1.4f, true);
                                }
                                if (i == 1)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.4f, "long", 1.3f, true);
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.3f, "long", 1.1f, true);
                                }
                                if (i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.2f, "long", 1f, true);
                                }
                                if (i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.1f, "long", 0.8f, true);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                StartCoroutine(DelayedAction7(2.1f));
                IEnumerator DelayedAction7(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(28, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction6_(2.5f));
                IEnumerator DelayedAction6_(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    StartCoroutine(DelayedActions(0.1f));
                    IEnumerator DelayedActions(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        StartCoroutine(ReapeatAction(0.05f));
                        IEnumerator ReapeatAction(float deltaTime)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                Vector3 bp = Boss.transform.position-new Vector3(0,1,0);
                                if (i == 0)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.5f, "long", 1.4f, true);
                                }
                                if (i == 1)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.4f, "long", 1.3f, true);
                                }
                                if (i == 2)
                                {
                                    bossfsmmethod.SetState("Slash 3");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.3f, "long", 1.1f, true);
                                }
                                if (i == 3)
                                {
                                    bossfsmmethod.SetState("Slash1");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.2f, "long", 1f, true);
                                }
                                if (i == 4)
                                {
                                    bossfsmmethod.SetState("Slash 2");
                                    Boss.GetComponent<BeamShoot>().BeamBorn(bp, 0f, 15, 1.1f, "long", 0.8f, true);
                                }
                                yield return new WaitForSeconds(deltaTime);
                            }
                            StartCoroutine(stop2(0.3f));
                            StartCoroutine(start2(0.4f));
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction8(2.4f));
                IEnumerator Boss2DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 6, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction9(2.8f));
                IEnumerator Boss2DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    boss2fsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(Boss2DelayedAction10(4.2f));
                IEnumerator Boss2DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 86, 0));
                    }
                }
                StartCoroutine(DelayedAction8(3.1f));
                IEnumerator DelayedAction8(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction9(4.2f));
                IEnumerator DelayedAction9(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(20, 68, 0));
                    }
                }
                StartCoroutine(DelayedAction10(5.2f));
                IEnumerator DelayedAction10(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(9));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(3.5f);
                        for (int i = 0; i < times; i++)
                        {
                            Boss.GetComponent<Sew>().dominate(20 * (i + 1), new Vector3(58, 9, 0), 6f);
                            Boss.GetComponent<Sew>().dominate(180-20 * (i + 1), new Vector3(36, 9, 0), 4.5f);
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(DelayedAction11(6f));
                IEnumerator DelayedAction11(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 9+1.2f, 0) + new Vector3(Mathf.Cos(8 * Mathf.PI / 9), Mathf.Sin(8 * Mathf.PI / 9), 0) * 35, 340, 10, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 9+1.2f, 0) + new Vector3(Mathf.Cos(8 * Mathf.PI / 9), Mathf.Sin(8 * Mathf.PI / 9), 0) * 37, 340, 10, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 9+1.2f, 0) + new Vector3(Mathf.Cos(8 * Mathf.PI / 9), Mathf.Sin(8 * Mathf.PI / 9), 0) * 39, 340, 10, 2, "common", 1.6f, true);

                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(36, 9 + 1.2f, 0) + new Vector3(Mathf.Cos(8 * Mathf.PI / 9), Mathf.Sin(8 * Mathf.PI / 9), 0) * 35, 340, 10, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(36, 9 + 1.2f, 0) + new Vector3(Mathf.Cos(8 * Mathf.PI / 9), Mathf.Sin(8 * Mathf.PI / 9), 0) * 37, 340, 10, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(36, 9 + 1.2f, 0) + new Vector3(Mathf.Cos(8 * Mathf.PI / 9), Mathf.Sin(8 * Mathf.PI / 9), 0) * 39, 340, 10, 2, "common", 1.6f, true);
                    ScreenShake.Shake();
                }
                StartCoroutine(DelayedAction12(7f));
                IEnumerator DelayedAction12(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(36, 9 + 1.4f, 0) + new Vector3(Mathf.Cos(Mathf.PI / 9), Mathf.Sin(Mathf.PI / 9), 0) * 35, 200, 10, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(36, 9 + 1.4f, 0) + new Vector3(Mathf.Cos(Mathf.PI / 9), Mathf.Sin(Mathf.PI / 9), 0) * 37, 200, 10, 2, "common", 1.6f, true);
                    Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(36, 9 + 1.4f, 0) + new Vector3(Mathf.Cos(Mathf.PI / 9), Mathf.Sin(Mathf.PI / 9), 0) * 39, 200, 10, 2, "common", 1.6f, true);
                    ScreenShake.Shake();
                    StartCoroutine(DelayedAction(0.5f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 9 + 1.4f, 0) + new Vector3(Mathf.Cos(Mathf.PI / 9), Mathf.Sin(Mathf.PI / 9), 0) * 35, 200, 10, 2, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 9 + 1.4f, 0) + new Vector3(Mathf.Cos(Mathf.PI / 9), Mathf.Sin(Mathf.PI / 9), 0) * 37, 200, 10, 2, "common", 1.6f, true);
                        Boss.GetComponent<BeamShoot>().BeamBorn(new Vector3(58, 9 + 1.4f, 0) + new Vector3(Mathf.Cos(Mathf.PI / 9), Mathf.Sin(Mathf.PI / 9), 0) * 39, 200, 10, 2, "common", 1.6f, true);
                        ScreenShake.Shake();
                    }
                    ScreenShake.Shake();
                }
                StartCoroutine(DelayedAction13(9f));
                IEnumerator DelayedAction13(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 8;
                }
                StartCoroutine(DelayedAction14(9.5f));
                IEnumerator DelayedAction14(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction18(11f));
                IEnumerator DelayedAction18(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method31()
            {
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                /////////////////////////////////////////////////
                StartCoroutine(DelayedAction1(0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(28, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction2(0.4f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction3(1.5f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(28, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction4(2f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(15));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(1.5f);
                        for (int i = 0; i < times; i++)
                        {
                            float a1 = UnityEngine.Random.Range(1f, 10f);
                            float a2 = UnityEngine.Random.Range(30f, 60f);
                            float a3 = UnityEngine.Random.Range(5f, 15f);
                            Boss.GetComponent<Sew>().dominate(10 * i * a1, new Vector3(a2,a3,0), 2.5f);
                            yield return new WaitForSeconds(0.1f);
                        }
                    }
                }
                StartCoroutine(DelayedAction5(6.5f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction6(6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method32()
            {
                var boss2fsmmethod = Boss2.LocateMyFSM("Control");
                var bossfsmmethod = Boss.LocateMyFSM("Control");
                var anim2 = Boss2.GetComponent<tk2dSpriteAnimator>();
                var anim = Boss.GetComponent<tk2dSpriteAnimator>();
                /////////////////////////////////////////////////
                StartCoroutine(DelayedAction1(0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(48, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction2(0.4f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction3(1.5f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(28, 68f, 0));
                    }
                }
                StartCoroutine(Boss2DelayedAction6(1.5f));
                StartCoroutine(DelayedAction4(2f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(28));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(1.5f);
                        for (int i = 0; i < times; i++)
                        {
                            StartCoroutine(Crazy(i));
                            yield return new WaitForSeconds(0.2f);
                        }
                    }
                    IEnumerator Crazy(int i)
                    {
                        Boss.GetComponent<Sew>().dominate(90 * (i + 1) + 60, new Vector3(48, 8, 0) + new Vector3(Mathf.Cos((i + 1) * Mathf.PI / 2), Mathf.Sin((i + 1) * Mathf.PI / 2), 0)*7, 1f);
                        Boss.GetComponent<Sew>().dominate(90 * (i + 1) + 60, new Vector3(48, 8, 0) + new Vector3(Mathf.Cos((i + 1) * Mathf.PI / 2), Mathf.Sin((i + 1) * Mathf.PI / 2), 0) * 17, 1f);
                        StartCoroutine(Crazy_Children(i,7));
                        StartCoroutine(Crazy_Children(i, 11));
                        StartCoroutine(Crazy_Children(i, 17));
                        yield return new WaitForSeconds(0f);
                    }
                    IEnumerator Crazy_Children(int i,float R)
                    {
                        yield return new WaitForSeconds(0.1f);
                        if (R>7)
                        {
                            if(i%2==1)
                            {
                                Boss.GetComponent<Sew>().dominate(90, new Vector3(48, 8, 0) + new Vector3(Mathf.Cos((i + 1) * Mathf.PI / 2), Mathf.Sin((i + 1) * Mathf.PI / 2), 0) * R, 1);
                            }
                        }
                        else
                        {
                            Boss.GetComponent<Sew>().dominate(90 * (i + 1) - 60, new Vector3(48, 8, 0) + new Vector3(Mathf.Cos((i + 1) * Mathf.PI / 2), Mathf.Sin((i + 1) * Mathf.PI / 2), 0) * R, 1);
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction5(3f));
                IEnumerator Boss2DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(28, 17, 0));
                        StartCoroutine(DelayedActio(0.2f));
                        IEnumerator DelayedActio(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            boss2fsmmethod.SetState("Slash1 Antic");
                        }
                        StartCoroutine(DelayedActions(0.3f));
                        IEnumerator DelayedActions(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            boss2fsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DA(0.7f));
                        IEnumerator DA(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x+2, 9.2f, 0), 0, 10, 1.5f, "short", 2.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x+1, 9.2f, 0), 0, 10, 1.5f, "short", 2.3f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.2f, 0), 0, 10, 1.5f, "short", 2f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x-1, 8.8f, 0), 0, 10, 1.5f, "short", 1.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x-2, 8.7f, 0), 0, 10, 1.5f, "short", 1.2f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x+2, 6.1f, 0), 0, 10, 1.5f, "short?", 2.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x+1, 6.1f, 0), 0, 10, 1.5f, "short?", 2.3f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 6.1f, 0), 0, 10, 1.5f, "short?", 2f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x-1, 6.5f, 0), 0, 10, 1.5f, "short?", 1.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x-2, 6.8f, 0), 0, 10, 1.5f, "short?", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction5(4.5f));
                StartCoroutine(Boss2DelayedAction6(6f));
                IEnumerator Boss2DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(64, 17, 0));
                        StartCoroutine(DelayedActio(0.2f));
                        IEnumerator DelayedActio(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            boss2fsmmethod.SetState("Slash1 Antic");
                        }
                        StartCoroutine(DelayedActions(0.3f));
                        IEnumerator DelayedActions(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            boss2fsmmethod.SetState("Stomp Antic");
                        }
                        StartCoroutine(DA(0.7f));
                        IEnumerator DA(float dt)
                        {
                            yield return new WaitForSeconds(dt);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 2, 9.2f, 0), 180, 10, 1.5f, "short?", 2.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 9.2f, 0), 180, 10, 1.5f, "short?", 2.3f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 9.2f, 0), 180, 10, 1.5f, "short?", 2f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 8.8f, 0), 180, 10, 1.5f, "short?", 1.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 2, 8.7f, 0), 180, 10, 1.5f, "short?", 1.2f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 2, 6.1f, 0), 180, 10, 1.5f, "short", 2.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x - 1, 6.1f, 0), 180, 10, 1.5f, "short", 2.3f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x, 6.1f, 0), 180, 10, 1.5f, "short", 2f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 1, 6.5f, 0), 180, 10, 1.5f, "short", 1.5f, true);
                            Boss2.GetComponent<BeamShoot>().BeamBorn(new Vector3(Boss2.transform.position.x + 2, 6.8f, 0), 180, 10, 1.5f, "short", 1.2f, true);
                            ScreenShake.Shake();
                        }
                    }
                }
                StartCoroutine(Boss2DelayedAction6(6.8f));
                StartCoroutine(Boss2DelayedAction6(7.6f));
                StartCoroutine(Boss2DelayedAction7(8.5f));
                IEnumerator Boss2DelayedAction7(float dt)
                {
                    yield return new WaitForSeconds(dt);
                    Boss2.GetComponent<Slash>().slash(Boss2.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss2.GetComponent<Slash>().slash(new Vector3(62, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction7(7.2f));
                IEnumerator DelayedAction7(float dt)
                {
                    yield return new WaitForSeconds(dt);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(60, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction8(7.5f));
                IEnumerator DelayedAction8(float dt)
                {
                    yield return new WaitForSeconds(dt);
                    bossfsmmethod.SetState("Dash Antic");
                }
                StartCoroutine(DelayedAction8(8.5f));
                StartCoroutine(DelayedAction9(9.5f));
                IEnumerator DelayedAction9(float dt)
                {
                    yield return new WaitForSeconds(dt);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
            public void Method33()
            {
                var bossfsmmethod = gameObject.LocateMyFSM("Control");
                var anim = gameObject.GetComponent<tk2dSpriteAnimator>();
                /////////////////////////////////////////////////
                StartCoroutine(DelayedAction1(0f));
                IEnumerator DelayedAction1(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(28, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction2(0.4f));
                IEnumerator DelayedAction2(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Slash1 Antic");
                    anim.ClipFps /= 2;
                }
                StartCoroutine(DelayedAction3(1.5f));
                IEnumerator DelayedAction3(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(28, 68f, 0));
                    }
                }
                StartCoroutine(DelayedAction4(2f));
                IEnumerator DelayedAction4(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    StartCoroutine(ReapeatAction(27));
                    IEnumerator ReapeatAction(int times)
                    {
                        DarkEffect.Dark(2f);
                        for (int i = 0; i < times; i++)
                        {
                            if(i<9)
                            {
                                Boss.GetComponent<Sew>().dominate(20 * i, new Vector3(52, 15, 0), 3f);
                                
                            }
                            if (9 <= i && i < 18)
                            {
                                Boss.GetComponent<Sew>().dominate(360 - 20 * i, new Vector3(42, 15, 0), 3f);
                            }
                            if (i >= 18)
                            {
                                Boss.GetComponent<Sew>().dominate(20 * i-240, new Vector3(47, 3.5f, 0), 3f);
                            }
                            yield return new WaitForSeconds(0.067f);
                        }
                    }
                }
                StartCoroutine(DelayedAction5(6.5f));
                IEnumerator DelayedAction5(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    Boss.GetComponent<Slash>().slash(Boss.transform.position);
                    StartCoroutine(DelayedAction(0.05f));
                    IEnumerator DelayedAction(float delayt)
                    {
                        yield return new WaitForSeconds(delayt);
                        Boss.GetComponent<Slash>().slash(new Vector3(62, 10.5f, 0));
                    }
                }
                StartCoroutine(DelayedAction6(6f));
                IEnumerator DelayedAction6(float delaytime)
                {
                    yield return new WaitForSeconds(delaytime);
                    bossfsmmethod.SetState("Set Idle Time");
                }
            }
        }
        //小骑士部分//
        private class SoulControl : MonoBehaviour//定义获取灵魂的类，注意类里面不能直接if
        {
            private float timer = 0f;
            private float interval = 0.5f;
            public void Update()//Update是Unity内置函数，会逐帧运行
            {
                timer += Time.deltaTime;//每一帧过去的时间：Time.deltaTime(同样是内置函数)
                if (Boss != null)//打前辈时执行
                {
                    if (timer >= interval)
                    {
                        timer = timer - interval;
                        if (HeroController.instance.playerData.MPCharge >= 0 && HeroController.instance.playerData.MPCharge <= 100)
                        {
                            HeroController.instance.playerData.AddMPCharge(-1);
                            GameCameras.instance.soulOrbFSM.SendEvent("MP GAIN");//更新贴图
                        }
                        if (HeroController.instance.playerData.MPCharge <0)
                        {
                            HeroController.instance.playerData.MPCharge = 0;
                        }
                        if (HeroController.instance.playerData.MPCharge >100)
                        {
                            HeroController.instance.playerData.MPCharge = 100;
                        }
                    }
                }
            }
        }
        public class GravityControl : MonoBehaviour
        {
            private Rigidbody2D rb;
            private float g = 0.79f;

            private bool rolling, deathDone, wasDead;
            private string stmt = "up";
            private Coroutine co;

            private float rollLock;
            private float artBlock;
            private string lastSpell = "Inactive";
            private string lastArt = "Idle";

            private bool downPending;
            private float downTimer;

            private const float Top = 9.15f, Bot = 6.20f, Mid = 7.675f;
            private const float DurUp = 0.1f;
            private const float DurDown = 0.08f;
            private const float Turns = 2f;
            private const float LockAfterCast = 0.1f;
            private const float DownWindow = 0.1f;
            private const float ArtGrace = 0.1f;

            void Start()
            {
                rb = HeroController.instance.GetComponent<Rigidbody2D>();

                On.HeroController.TakeDamage += OnHit;
                On.HeroController.Jump += OnHeroJump;
                On.HeroController.CanJump += OnCanJump;
                On.HeroController.CanNailArt += OnCanNailArt;
                On.HeroController.CanNailCharge += OnCanNailCharge;

                SetInputsEnabled(true);
            }

            void OnDisable()
            {
                if (HeroController.instance != null) ResetPose();
            }

            void OnDestroy()
            {
                On.HeroController.TakeDamage -= OnHit;
                On.HeroController.Jump -= OnHeroJump;
                On.HeroController.CanJump -= OnCanJump;
                On.HeroController.CanNailArt -= OnCanNailArt;
                On.HeroController.CanNailCharge -= OnCanNailCharge;

                if (HeroController.instance != null) ResetPose();
            }

            // ================== 剑技状态 ==================

            static bool ArtActive()
            {
                if (Hero == null) return false;

                foreach (var f in Hero.GetComponents<PlayMakerFSM>())
                {
                    if (f == null || f.FsmName != "Nail Arts") continue;

                    string s = f.ActiveStateName;
                    if (string.IsNullOrEmpty(s)) return false;
                    if (s == "Idle" || s == "Inactive") return false;

                    return true;
                }

                return false;
            }

            private bool BlockNailArt()
            {
                if (Boss == null) return false;
                return rolling || artBlock > 0f;
            }

            private bool OnCanNailArt(On.HeroController.orig_CanNailArt orig, HeroController self)
            {
                if (BlockNailArt()) return false;
                return orig(self);
            }

            private bool OnCanNailCharge(On.HeroController.orig_CanNailCharge orig, HeroController self)
            {
                if (BlockNailArt()) return false;
                return orig(self);
            }

            private void CancelNailArtCharge()
            {
                if (Hero == null) return;

                foreach (var f in Hero.GetComponents<PlayMakerFSM>())
                {
                    if (f == null || f.FsmName != "Nail Arts") continue;

                    string s = f.ActiveStateName;
                    if (string.IsNullOrEmpty(s) || s == "Idle" || s == "Inactive") continue;

                    f.SetState("Idle");
                    break;
                }
            }

            // ================== 跳跃拦截 ==================

            private bool OnCanJump(On.HeroController.orig_CanJump orig, HeroController self)
            {
                if (Boss != null && Hero != null && IsBottomOrRolling()) return false;
                return orig(self);
            }

            private void OnHeroJump(On.HeroController.orig_Jump orig, HeroController self)
            {
                if (Boss == null || Hero == null) { orig(self); return; }
                if (IsBottomOrRolling()) return;
                orig(self);
            }

            private bool IsBottomOrRolling()
            {
                if (Hero == null) return false;
                if (rolling) return true;
                return Hero.transform.position.y <= 8f;
            }

            // ================== 主循环 ==================

            void Update()
            {
                bool dead = HeroController.instance.playerData.health <= 0;
                if (dead)
                {
                    if (!deathDone) { deathDone = true; StopRoll(); Pose(Top, false); }
                    wasDead = true;
                    return;
                }
                if (wasDead) { wasDead = false; deathDone = false; StopRoll(); ResetPose(); }

                if (Boss == null || rb == null) return;

                var ia = GameManager.instance.inputHandler.inputActions;
                float y = Hero.transform.position.y;

                if (!rolling) stmt = y < Mid ? "down" : "up";

                if (rollLock > 0f) rollLock -= Time.deltaTime;
                if (artBlock > 0f) artBlock -= Time.deltaTime;

                DetectSpell();
                DetectArt();

                if (!rolling && !GameControlsGravity())
                {
                    bool fastFall = stmt == "up"
                                    && ia.down.IsPressed && ia.dreamNail.IsPressed
                                    && rb.gravityScale != 0f;

                    rb.gravityScale = fastFall ? 20f : g;
                }

                // ---------------- 下翻 ----------------
                if (!rolling && stmt == "up" && y < 9.2f && rollLock <= 0f && !Busy()
                    && !ArtActive() && !Cast(lastSpell) && ia.down.IsPressed && !downPending)
                {
                    downPending = true;
                    downTimer = DownWindow;
                    artBlock = DownWindow;
                }

                if (downPending)
                {
                    downTimer -= Time.deltaTime;

                    if (Cast(lastSpell) || rolling || stmt != "up" || rollLock > 0f || ArtActive())
                    {
                        downPending = false;
                    }
                    else if (downTimer <= 0f)
                    {
                        downPending = false;
                        if (y < 9.2f && !Busy() && !ArtActive()) Roll(Bot, "down", DurDown);
                    }
                }

                // ---------------- 上翻 ----------------
                if (!rolling && rollLock <= 0f && y < 9.2f && stmt == "down"
                    && (ia.up.IsPressed || ia.jump.IsPressed) && !Busy()
                    && !ArtActive())
                {
                    Roll(Top, "up", DurUp);
                }

                if (y <= Bot + 0.05f) g = -0.79f;
                if (y >= Top - 0.05f) g = 0.79f;

                bool locked = rolling || y <= 8f;

                ia.jump.Enabled = true;
                ia.focus.Enabled = !locked;
                ia.cast.Enabled = !locked;
                ia.quickCast.Enabled = !locked;
                SpellFsm(!locked);

                if (y <= 5f) Hero.transform.position = new Vector3(43, 12, 0);
            }

            // ================== 重力归属 ==================

            static bool GameControlsGravity()
            {
                var hc = HeroController.instance;
                if (hc == null) return true;

                if (hc.cState != null && (hc.cState.superDashing || hc.cState.dashing)) return true;

                if (GameManager.instance != null && GameManager.instance.inputHandler != null
                    && GameManager.instance.inputHandler.inputActions.superDash.IsPressed) return true;

                if (Hero != null)
                {
                    foreach (var f in Hero.GetComponents<PlayMakerFSM>())
                    {
                        if (f == null || f.FsmName != "Spell Control") continue;

                        string s = f.ActiveStateName;
                        if (!string.IsNullOrEmpty(s) && s != "Inactive" && s != "Can Cast?") return true;
                    }
                }

                return false;
            }

            // ================== 翻滚 ==================

            void Roll(float target, string face, float dur)
            {
                CancelNailArtCharge();

                stmt = face;
                g = 0f;
                rb.gravityScale = 0f;
                co = StartCoroutine(Anim(target, dur));
            }

            IEnumerator Anim(float target, float dur)
            {
                rolling = true;

                float start = Hero.transform.position.y, t = 0f;

                float spin = HeroController.instance.cState.facingRight ? 1f : -1f;
                if (Hero.transform.localScale.y > 0f) spin = -spin;

                while (t < 1f)
                {
                    t = Mathf.Min(1f, t + Time.deltaTime / dur);

                    Vector3 p = Hero.transform.position;
                    p.y = Mathf.Lerp(start, target, t);
                    Hero.transform.position = p;

                    Hero.transform.eulerAngles = new Vector3(0f, 0f, t * 360f * Turns * spin);

                    Anim("Run");
                    yield return null;
                }

                Pose(target, target < Mid);

                rolling = false;
                co = null;
                artBlock = ArtGrace;

                SyncLock();
            }

            void StopRoll()
            {
                if (co != null) { StopCoroutine(co); co = null; }
                rolling = false;
            }

            // ================== 输入 ==================

            void SyncLock()
            {
                if (GameManager.instance == null || GameManager.instance.inputHandler == null) return;

                var ia = GameManager.instance.inputHandler.inputActions;
                float y = Hero != null ? Hero.transform.position.y : Top;
                bool locked = rolling || y <= 8f;

                ia.jump.Enabled = true;
                ia.focus.Enabled = !locked;
                ia.cast.Enabled = !locked;
                ia.quickCast.Enabled = !locked;
                SpellFsm(!locked);
            }

            static void SetInputsEnabled(bool on)
            {
                if (GameManager.instance == null || GameManager.instance.inputHandler == null) return;

                var ia = GameManager.instance.inputHandler.inputActions;
                ia.jump.Enabled = true;
                ia.focus.Enabled = on;
                ia.cast.Enabled = on;
                ia.quickCast.Enabled = on;
            }

            // ================== 姿态 ==================

            void Pose(float y, bool bottom)
            {
                Vector3 p = Hero.transform.position;
                p.y = y;
                Hero.transform.position = p;

                Hero.transform.eulerAngles = Vector3.zero;
                Hero.transform.localScale = new Vector3(Hero.transform.localScale.x, bottom ? -1f : 1f, 1f);

                g = bottom ? -0.79f : 0.79f;
                stmt = bottom ? "down" : "up";

                if (rb != null)
                {
                    rb.gravityScale = g;
                    rb.velocity = Vector2.zero;
                }
            }

            void ResetPose()
            {
                if (Hero == null) return;

                Hero.transform.eulerAngles = Vector3.zero;
                Hero.transform.localScale = new Vector3(Hero.transform.localScale.x, 1f, 1f);

                stmt = "up";
                g = 0.79f;
                rollLock = 0f;
                artBlock = 0f;
                downPending = false;
                downTimer = 0f;
                lastSpell = "Inactive";
                lastArt = "Idle";

                if (rb != null) rb.gravityScale = g;

                SetInputsEnabled(true);
                SpellFsm(true);
            }

            // ================== 状态 ==================

            static bool Busy()
            {
                var hc = HeroController.instance;
                if (hc == null || hc.cState == null) return false;

                if (hc.cState.dashing || hc.cState.superDashing) return true;

                if (Hero == null) return false;

                foreach (var f in Hero.GetComponents<PlayMakerFSM>())
                {
                    if (f == null || f.FsmName != "Spell Control") continue;

                    string s = f.ActiveStateName;
                    if (s != null && (s.Contains("Quake") || s.Contains("Q2"))) return true;
                }

                return false;
            }

            void OnHit(On.HeroController.orig_TakeDamage orig, HeroController self,
                GameObject go, CollisionSide side, int dmg, int haz)
            {
                orig(self, go, side, dmg, haz);

                if (Boss == null || Hero == null) return;
                if (rolling) return;
                if (self.playerData.health <= 0) return;

                var cs = self.cState;
                if (cs == null || cs.dashing || cs.superDashing || cs.invulnerable) return;

                float y = Hero.transform.position.y;
                if (y < Bot - 0.15f || y > Top + 0.05f) return;

                bool bottom = y < Mid;
                Pose(bottom ? Bot : Top, bottom);
            }

            // ================== 法术 / 剑技检测 ==================

            void DetectSpell()
            {
                if (Hero == null) return;

                string now = "Inactive";
                foreach (var f in Hero.GetComponents<PlayMakerFSM>())
                {
                    if (f == null || f.FsmName != "Spell Control") continue;
                    now = f.ActiveStateName;
                    break;
                }
                if (now == lastSpell) return;

                if (Cast(lastSpell) && !Cast(now))
                    rollLock = LockAfterCast;

                lastSpell = now;
            }

            static bool Cast(string s)
            {
                if (string.IsNullOrEmpty(s) || s == "Inactive" || s == "Can Cast?") return false;

                return s.Contains("Quake") || s.Contains("Q2") || s.Contains("Fireball")
                    || s.Contains("Scream") || s.Contains("Shriek") || s.Contains("Wraith")
                    || s.Contains("Cast");
            }

            void DetectArt()
            {
                if (Hero == null) return;

                string now = "Idle";
                foreach (var f in Hero.GetComponents<PlayMakerFSM>())
                {
                    if (f == null || f.FsmName != "Nail Arts") continue;
                    now = f.ActiveStateName;
                    break;
                }
                if (now == lastArt) return;

                if (IsArt(lastArt) && !IsArt(now))
                    rollLock = LockAfterCast;

                lastArt = now;
            }

            static bool IsArt(string s)
            {
                if (string.IsNullOrEmpty(s) || s == "Idle" || s == "Inactive") return false;
                return s.Contains("Slash") || s.Contains("Cyclone");
            }

            // ================== 动画 / FSM ==================

            static void Anim(string clip)
            {
                if (Hero == null) return;

                var t = Hero.GetComponent<tk2dSpriteAnimator>();
                if (t != null) t.Play(clip);
            }

            static void SpellFsm(bool on)
            {
                if (Hero == null) return;

                foreach (var f in Hero.GetComponents<PlayMakerFSM>())
                {
                    if (f == null) continue;
                    if (f.FsmName != "Spell Control" && f.FsmName != "Focus") continue;
                    if (f.enabled == on) continue;

                    if (!on) f.SetState("Inactive");
                    f.enabled = on;
                }
            }
        }
        public class GeoRain : MonoBehaviour
        {
            public static GeoRain Instance;
            public static GameObject boss;

            private const float Interval = 10f;     // 生成间隔
            private const float MinX = 35f;
            private const float MaxX = 60f;
            private const float MinY = 8f;
            private const float MaxY = 16f;
            private const float GeoScale = 1.1f;

            private float timer;
            private static GameObject _prefab;

            void Awake() { Instance = this; }

            void Update()
            {
                if (Boss == null) return;

                if (_prefab == null) BuildPrefab();

                timer += Time.deltaTime;
                if (timer < Interval) return;
                timer = 0f;

                SpawnOne();
            }

            // ================= 自建圆形吉欧预制体 =================
            private static void BuildPrefab()
            {
                GameObject go = new GameObject("Mod Geo Prefab");

                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = MakeSwordCircleSprite(64, Color.white, new Color(0.12f, 0.12f, 0.12f, 1f));
                sr.color = Color.white;
                sr.sortingLayerName = "Enemies";
                sr.sortingOrder = 100;

                CircleCollider2D col = go.AddComponent<CircleCollider2D>();
                col.radius = 0.45f;
                col.isTrigger = true;

                Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;

                go.SetActive(false);
                _prefab = go;
            }

            private static Sprite MakeSwordCircleSprite(int size, Color circleColor, Color swordColor)
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Bilinear;

                Color[] px = new Color[size * size];
                float r = size * 0.5f;
                Vector2 c = new Vector2(r, r);

                // ---------- 剑的几何参数（像素坐标，原点在左下）----------
                float cx = r;
                float cy = r;

                float halfW = size * 0.07f;                  // 剑身半宽（矩形）
                float bladeBottom = cy - size * 0.20f;       // 剑身下沿
                float bladeTop = cy + size * 0.16f;          // 剑身上沿 = 三角底边
                float tipTop = cy + size * 0.36f;            // 剑尖

                float guardHalfW = size * 0.16f;             // 剑格半宽
                float guardBottom = bladeBottom - size * 0.03f;

                float gripHalfW = size * 0.035f;             // 握柄半宽
                float gripBottom = guardBottom - size * 0.16f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float fx = x + 0.5f;
                        float fy = y + 0.5f;

                        // 圆形，边缘 1 像素软过渡
                        float d = Vector2.Distance(new Vector2(fx, fy), c);
                        float circleAlpha = Mathf.Clamp01(r - d);

                        if (circleAlpha <= 0f)
                        {
                            px[y * size + x] = new Color(0f, 0f, 0f, 0f);
                            continue;
                        }

                        // 剑身（矩形）
                        bool inBlade = Mathf.Abs(fx - cx) <= halfW
                                    && fy >= bladeBottom && fy <= bladeTop;

                        // 剑尖（三角形，越往上越窄）
                        bool inTip = fy > bladeTop && fy <= tipTop
                                  && Mathf.Abs(fx - cx) <= halfW * (tipTop - fy) / (tipTop - bladeTop);

                        // 剑格（横矩形）
                        bool inGuard = Mathf.Abs(fx - cx) <= guardHalfW
                                    && fy >= guardBottom && fy < bladeBottom;

                        // 握柄（竖矩形）
                        bool inGrip = Mathf.Abs(fx - cx) <= gripHalfW
                                   && fy >= gripBottom && fy < guardBottom;

                        Color col = (inBlade || inTip || inGuard || inGrip) ? swordColor : circleColor;
                        col.a *= circleAlpha;

                        px[y * size + x] = col;
                    }
                }

                tex.SetPixels(px);
                tex.Apply();

                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }

            // ================= 生成 =================
            private void SpawnOne()
            {
                Vector3 pos = new Vector3(Random.Range(MinX, MaxX), Random.Range(MinY, MaxY), 0f);

                GameObject geo = Instantiate(_prefab, pos, Quaternion.identity);
                geo.name = "Mod Geo";
                geo.SetActive(true);
                geo.transform.localScale = Vector3.one * GeoScale;

                int kind = 2;
                GeoMarker marker = geo.GetComponent<GeoMarker>();
                if (marker == null) marker = geo.AddComponent<GeoMarker>();
                marker.kind = kind;
            }
            
        }

        /// <summary>圆形吉欧：蜂群集结吸附 + 靠近拾取。</summary>
        public class GeoMarker : MonoBehaviour
        {
            public int kind = 2;       // 白
            private bool applied;

            private const float PickupRadius = 0.9f;   // 离 Hero 多近算拾取
            private const float AttractSpeed = 25f;    // 蜂群集结吸附速度

            private void Update()
            {
                if (applied || kind < 0) return;
                if (Hero == null) return;

                float dist = Vector2.Distance(transform.position, Hero.transform.position);

                // 蜂群集结：装备 1 号护符时自动飞向 Hero
                if (HasGatheringSwarm())
                {
                    transform.position = Vector2.MoveTowards(
                        transform.position, Hero.transform.position,
                        AttractSpeed * Time.deltaTime);
                }

                if (dist <= PickupRadius) Collect();
            }

            private static bool HasGatheringSwarm()
            {
                PlayerData pd = PlayerData.instance;
                return pd != null && pd.equippedCharm_1;
            }

            private void Collect()
            {
                if (applied || kind < 0) return;

                applied = true;
                int k = kind;
                kind = -1;

                Apply(k);
                gameObject.Recycle();
            }

            private void Apply(int k)
            {
                PlayerData pd = PlayerData.instance;
                if (pd != null)
                {
                    pd.AddMPCharge(50);
                    Hero.GetComponent<SpiralFireBallShoot>().firefirefire(0, new Vector3(-3,3,0), Hero.transform.position);
                    Hero.GetComponent<SpiralFireBallShoot>().firefirefire(0, new Vector3(0, 5, 0), Hero.transform.position);
                    Hero.GetComponent<SpiralFireBallShoot>().firefirefire(0, new Vector3(3, 3, 0), Hero.transform.position);
                    if (GameCameras.instance != null && GameCameras.instance.soulOrbFSM != null)
                    GameCameras.instance.soulOrbFSM.SendEvent("MP GAIN");
                }
            }
        }
        
    }
    
}

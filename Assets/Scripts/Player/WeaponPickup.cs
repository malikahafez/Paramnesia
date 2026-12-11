using UnityEngine;

namespace StealthGame.Player
{
    /// <summary>
    /// Physical collectible weapon pickup for sequential room unlocks (Sword in Room 1, Spear in Room 2, Axe in Room 3).
    /// </summary>
    public class WeaponPickup : MonoBehaviour
    {
        public PlayerCharacterController.WeaponType weaponType = PlayerCharacterController.WeaponType.Sword;
        public bool autoPickupOnTouch = true;
        public float bobAmplitude = 0.08f;
        public float rotateSpeed = 55f;

        private float _baseY;
        private bool _collected;
        private Transform _playerTransform;
        private PlayerCharacterController _playerController;
        private bool _playerInRange;

        private void Start()
        {
            var existingPlayer = FindFirstObjectByType<PlayerCharacterController>();
            if (existingPlayer != null && existingPlayer.IsWeaponUnlocked(weaponType))
            {
                Destroy(gameObject);
                return;
            }

            if (GameProgressManager.Instance != null &&
                GameProgressManager.Instance.unlockedWeapons != null &&
                GameProgressManager.Instance.unlockedWeapons.Length >= 3 &&
                GameProgressManager.Instance.unlockedWeapons[(int)weaponType])
            {
                Destroy(gameObject);
                return;
            }

            _baseY = transform.position.y;

            var col = GetComponent<SphereCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<SphereCollider>();
            }
            col.radius = 1.1f;
            col.isTrigger = true;

            if (GetComponentInChildren<Light>() == null)
            {
                var lightObj = new GameObject("PickupGlow");
                lightObj.transform.SetParent(transform, false);
                lightObj.transform.localPosition = Vector3.up * 0.25f;
                var pointLight = lightObj.AddComponent<Light>();
                pointLight.type = LightType.Point;
                pointLight.color = new Color(1.0f, 0.85f, 0.45f);
                pointLight.range = 2.6f;
                pointLight.intensity = 1.6f;
            }
        }

        private void Update()
        {
            if (_collected) return;

            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
            Vector3 p = transform.position;
            p.y = _baseY + Mathf.Sin(Time.time * 2.4f) * bobAmplitude;
            transform.position = p;

            if (_playerTransform == null)
            {
                // Look the player up once and cache it, instead of a tag search + GetComponent every frame.
                var pObj = GameObject.FindGameObjectWithTag("Player");
                if (pObj != null)
                {
                    _playerTransform = pObj.transform;
                    _playerController = pObj.GetComponent<PlayerCharacterController>();
                }
            }

            if (_playerTransform != null)
            {
                float dist = Vector3.Distance(_playerTransform.position + Vector3.up * 0.9f, transform.position);
                _playerInRange = dist <= 2.4f;

                var pcc = _playerController;
                if (pcc != null && !pcc.IsDead)
                {
                    if ((_playerInRange && Input.GetKeyDown(KeyCode.E)) || (autoPickupOnTouch && dist <= 1.25f))
                    {
                        CollectWeapon(pcc);
                    }
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected || !autoPickupOnTouch) return;
            var pcc = other.GetComponentInParent<PlayerCharacterController>();
            if (pcc != null && !pcc.IsDead)
            {
                CollectWeapon(pcc);
            }
        }

        private void CollectWeapon(PlayerCharacterController pcc)
        {
            if (_collected || pcc == null) return;
            _collected = true;

            pcc.UnlockWeapon(weaponType, true);
            pcc.ShowStatusMessage(GetUnlockBanner(weaponType));

            if (GameProgressManager.Instance != null)
            {
                GameProgressManager.Instance.SavePlayerState(
                    pcc.currentHealth, pcc.maxHealth, (int)pcc.equippedWeapon, pcc.unlockedWeapons);
                GameProgressManager.Instance.SaveProgressToDisk();
            }

            AudioManager.Instance?.PlaySFX(AudioManager.Instance.weaponSwitchClip, 0.7f);
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.weaponUnlockFanfareClip, 0.85f);

            EnemyCombatTarget.SpawnHitSparkBurst(transform.position + Vector3.up * 0.3f, 24);
            Destroy(gameObject);
        }

        private static string GetUnlockBanner(PlayerCharacterController.WeaponType type)
        {
            switch (type)
            {
                case PlayerCharacterController.WeaponType.Sword:
                    return "WEAPON UNLOCKED: SWORD [1] — Fast 3-Hit Combo & 2.5x Boss Flesh Carver!";
                case PlayerCharacterController.WeaponType.Spear:
                    return "WEAPON UNLOCKED: SPEAR [2] — 3.2m Reach & 360° Whirlwind Finisher!";
                case PlayerCharacterController.WeaponType.Axe:
                    return "WEAPON UNLOCKED: BATTLE AXE [3] — 1.25x Brute Cleave & Boss Armor Breaker!";
                default:
                    return $"WEAPON UNLOCKED: {type}!";
            }
        }

        private void OnGUI()
        {
            if (_collected || autoPickupOnTouch || !_playerInRange || Time.timeScale == 0f) return;

            GUIStyle style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = new Color(1f, 0.92f, 0.55f);
            float w = 260f;
            float h = 34f;
            GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.62f, w, h),
                $"Press [E] to Equip {weaponType}", style);
        }
    }
}

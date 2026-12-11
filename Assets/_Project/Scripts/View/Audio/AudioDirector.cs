using DeadFrequency.Controller;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Interaction;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadFrequency.View.Audio
{
    /// <summary>
    /// Maps game events to sounds. It only listens to what clients already receive (combat batches,
    /// toasts, replicated state) plus the owner's own predicted actions, so audio needs no extra network
    /// traffic, and the local player's pickups make a sound the moment they press the key.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        GameState m_LastState = (GameState)255;
        int m_LastCountdown = -1;
        int m_LastLevel = -1;
        int m_LastXp = -1;
        int m_LastHealth = -1;
        float m_LastDashCooldown;
        float m_NextGroan;
        PlayerInteractor m_Interactor;

        void OnEnable()
        {
            CombatSystem.BatchReceived += HandleBatch;
            OrderManager.ToastReceived += HandleToast;
        }

        void OnDisable()
        {
            CombatSystem.BatchReceived -= HandleBatch;
            OrderManager.ToastReceived -= HandleToast;
            BindInteractor(null);
        }

        void Update()
        {
            var flow = GameFlowController.Instance;
            UpdateMood(flow);
            if (flow == null)
            {
                m_LastState = (GameState)255;
                m_LastLevel = m_LastXp = m_LastHealth = -1;
                AudioService.SetHelicopter(0f);
                return;
            }

            UpdateFlow(flow);
            UpdateTeam();
            UpdateLocalPlayer();
            UpdateGroans(flow);
            UpdateHelicopter(flow);
        }

        // ------------------------------------------------------------------ music

        void UpdateMood(GameFlowController flow)
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == GameConstants.Scenes.Lobby)
            {
                AudioService.SetMood(MusicMood.Lobby);
                return;
            }
            if (flow == null || scene != GameConstants.Scenes.Game)
            {
                AudioService.SetMood(MusicMood.Menu);
                return;
            }
            if (flow.State == GameState.GameOver)
            {
                AudioService.SetMood(MusicMood.Silent);
                return;
            }

            // Danger: how many zombies are close, plus a boost once the helicopter is on its way.
            Vector3 me = AudioService.ListenerPosition();
            int near = 0;
            foreach (var z in ZombieController.Spawned)
            {
                var p = z.transform.position;
                if ((p.x - me.x) * (p.x - me.x) + (p.z - me.z) * (p.z - me.z) < 20f * 20f) near++;
            }
            float intensity = flow.State == GameState.Playing ? near / 35f + (flow.EvacCalled ? 0.35f : 0f) : 0f;
            AudioService.SetMood(MusicMood.Match, intensity);
        }

        // ------------------------------------------------------------------ match flow

        void UpdateFlow(GameFlowController flow)
        {
            if (flow.State == GameState.Countdown)
            {
                int n = Mathf.CeilToInt(flow.SecondsRemaining);
                if (n != m_LastCountdown && n is > 0 and <= 3) AudioService.Play(Sfx.CountdownBeep, 0.8f, 0f);
                m_LastCountdown = n;
            }

            if (flow.State == m_LastState) return;
            var previous = m_LastState;
            m_LastState = flow.State;
            if (previous == (GameState)255) return; // joined mid-state: no stinger

            if (flow.State == GameState.Playing) AudioService.Play(Sfx.CountdownGo, 0.8f, 0f);
            if (flow.State == GameState.GameOver)
                AudioService.Play(flow.Result == MatchResult.Victory ? Sfx.Victory : Sfx.Defeat, 1f, 0f);
        }

        void UpdateTeam()
        {
            var team = TeamProgression.Instance;
            if (team == null) return;
            if (m_LastLevel >= 0 && team.Level > m_LastLevel) AudioService.Play(Sfx.LevelUp, 0.8f, 0f);
            else if (m_LastXp >= 0 && team.Xp > m_LastXp) AudioService.Play(Sfx.XpPickup, 0.35f, 0.12f);
            m_LastLevel = team.Level;
            m_LastXp = team.Xp;
        }

        // ------------------------------------------------------------------ local player

        void UpdateLocalPlayer()
        {
            var local = PlayerIdentity.Local;
            if (local == null)
            {
                BindInteractor(null);
                return;
            }

            if (local.TryGetComponent(out PlayerInteractor interactor) && interactor != m_Interactor) BindInteractor(interactor);

            if (local.TryGetComponent(out PlayerHealth health))
            {
                if (m_LastHealth >= 0 && health.Health < m_LastHealth && health.IsAlive) AudioService.Play(Sfx.PlayerHurt, 0.7f);
                m_LastHealth = health.Health;
            }

            if (local.TryGetComponent(out PlayerMovementController movement))
            {
                float cd = movement.DashCooldownRemaining;
                if (cd > m_LastDashCooldown + 0.2f) AudioService.Play(Sfx.Dash, 0.7f);
                m_LastDashCooldown = cd;
            }
        }

        void BindInteractor(PlayerInteractor interactor)
        {
            if (m_Interactor != null)
            {
                m_Interactor.InteractSent -= HandleInteractSent;
                m_Interactor.InteractConfirmed -= HandleInteractConfirmed;
                m_Interactor.InteractRejected -= HandleInteractRejected;
                m_Interactor.DropSent -= HandleDropSent;
            }
            m_Interactor = interactor;
            if (m_Interactor == null) return;
            m_Interactor.InteractSent += HandleInteractSent;
            m_Interactor.InteractConfirmed += HandleInteractConfirmed;
            m_Interactor.InteractRejected += HandleInteractRejected;
            m_Interactor.DropSent += HandleDropSent;
        }

        bool m_PendingPickup;

        // Predicted pickups sound instantly; everything else waits for the server's answer.
        void HandleInteractSent(ItemId predicted)
        {
            m_PendingPickup = predicted != ItemId.None;
            if (m_PendingPickup) AudioService.Play(Sfx.ItemPickup, 0.8f);
        }

        void HandleInteractConfirmed()
        {
            if (!m_PendingPickup) AudioService.Play(Sfx.Deliver, 0.8f, 0f);
            m_PendingPickup = false;
        }

        void HandleInteractRejected(InteractResult result)
        {
            m_PendingPickup = false;
            AudioService.Play(Sfx.Rejected, 0.7f, 0f);
        }

        void HandleDropSent() => AudioService.Play(Sfx.ItemDrop, 0.7f);

        // ------------------------------------------------------------------ world

        void HandleBatch(CombatBatch batch)
        {
            for (int i = 0; i < batch.ShotCount; i++)
            {
                var shot = batch.Shots[i];
                Sfx sfx = shot.Shooter == 255 ? Sfx.Turret : shot.Weapon switch
                {
                    WeaponId.Pistol => Sfx.Pistol,
                    WeaponId.Shotgun => Sfx.Shotgun,
                    WeaponId.FireAxe => Sfx.Axe,
                    WeaponId.NailGun => Sfx.NailGun,
                    WeaponId.Taser => Sfx.Taser,
                    _ => Sfx.Drone,
                };
                AudioService.PlayAt(sfx, shot.From, sfx == Sfx.Shotgun ? 0.9f : 0.6f);
            }

            for (int i = 0; i < batch.HitCount; i++)
            {
                var hit = batch.Hits[i];
                var position = new Vector3(hit.X, 0f, hit.Z);
                if (hit.IsKill) AudioService.PlayAt(Sfx.ZombieDeath, position, 0.6f, 0.15f);
                else AudioService.PlayAt(hit.IsCrit ? Sfx.Crit : Sfx.Hit, position, 0.45f, 0.1f);
            }
        }

        void UpdateGroans(GameFlowController flow)
        {
            if (flow.State != GameState.Playing || Time.time < m_NextGroan || ZombieController.Spawned.Count == 0) return;
            m_NextGroan = Time.time + Random.Range(0.6f, 2.2f);
            var zombie = ZombieController.Spawned[Random.Range(0, ZombieController.Spawned.Count)];
            AudioService.PlayAt(Sfx.ZombieGroan, zombie.transform.position, 0.55f, 0.15f);
        }

        void UpdateHelicopter(GameFlowController flow)
        {
            var evac = EvacZone.Instance;
            AudioService.SetHelicopter(evac != null ? evac.HelicopterLoudness : 0f);
        }

        void HandleToast(ToastType type, byte argument)
        {
            switch (type)
            {
                case ToastType.OrderComplete: AudioService.Play(Sfx.OrderComplete, 0.85f, 0f); break;
                case ToastType.OrderFailed: AudioService.Play(Sfx.OrderFailed, 0.9f, 0f); break;
                case ToastType.NewOrder: AudioService.Play(Sfx.NewOrder, 0.7f, 0f); break;
                case ToastType.SignalSent: AudioService.Play(Sfx.SignalSent, 0.8f, 0f); break;
                case ToastType.EvacCalled: AudioService.Play(Sfx.EvacCalled, 0.8f, 0f); break;
                case ToastType.PlayerDowned: AudioService.Play(Sfx.Downed, 0.8f, 0f); break;
                case ToastType.PlayerRevived: AudioService.Play(Sfx.Revived, 0.8f, 0f); break;
            }
        }
    }
}

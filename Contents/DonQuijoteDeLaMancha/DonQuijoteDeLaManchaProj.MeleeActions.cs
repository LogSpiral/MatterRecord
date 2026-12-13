using MatterRecord.Contents.DonQuijoteDeLaMancha.Core;
using MatterRecord.Contents.DonQuijoteDeLaMancha.Core.MeleeCore;
using MatterRecord.Contents.DonQuijoteDeLaMancha.Core.StandardMelee;
using MatterRecord.Contents.DonQuijoteDeLaMancha.Core.Visuals;
using MatterRecord.Contents.TortoiseShell;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria.Audio;
using MatterRecord.Contents.TheManInTheHighCastle;
using MatterRecord.Contents.EternalWine;
using System.Collections.Generic;
using System.IO;
namespace MatterRecord.Contents.DonQuijoteDeLaMancha;

partial class DonQuijoteDeLaManchaProj
{
    private class CustomSwooshInfo : SwooshInfo
    {
        private bool _wingTimeRestored;
        private bool _comboAdded;

        public override void OnStartSingle()
        {
            _wingTimeRestored = false;
            _comboAdded = false;
            base.OnStartSingle();
        }

        public void HandleHit(Entity victim, int damageDone)
        {
            var player = Owner as Player;
            if (player == null) return;
            var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();

            if (DonQuijoteProgression.Tier7_HitRestoreWing && !_wingTimeRestored && player.wingTimeMax > 0)
            {
                player.wingTime += 1f;
                if (player.wingTime > player.wingTimeMax)
                    player.wingTime = player.wingTimeMax;
                _wingTimeRestored = true;
            }

            if (!_comboAdded && mplr.TryAddCombo())
                _comboAdded = true;
        }
    }

    private class DonQuijoteDeLaManchaDash : MeleeAction
    {
        public override bool Attacktive => Factor < .65f;

        private Vector2 originVelocity;
        private WindMill windMill;
        private bool _noMovement;
        private bool _wingTimeRestored;
        private bool _comboAdded;

        public override void OnEndAttack()
        {
            if (Projectile.owner != Main.myPlayer) return;

            Player plr = Owner as Player;

            if (!_noMovement)
            {
                Owner.velocity *= MathHelper.Clamp(.05f * (1 + MathF.Sqrt(originVelocity.Length())), 0, 1);
                Owner.velocity += originVelocity * MathF.Pow(0.9f, originVelocity.Length());
                plr?.fallStart = (int)(plr.position.Y / 16f);
            }

            if (plr != null)
            {
                var mplr = plr.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
                if (DonQuijoteProgression.Tier2_StabAfterDash)
                {
                    var maxT = 60;
                    if (mplr.itemDefinition != null && mplr.itemDefinition.Type > 0)
                        maxT = new Item(mplr.itemDefinition.Type).useAnimation;
                    mplr.StabTimeLeft = Math.Max((maxT < 30 ? 6 * maxT + 300 : 12 * maxT + 120) * 3 / 4, 300);
                }
                else
                {
                    mplr.StabTimeLeft = 0;
                }
                mplr.NextHitImmune = false;
                mplr.Dashing = false;
                mplr.SendSyncAI();

                if (!_noMovement && Main.netMode is NetmodeID.MultiplayerClient)
                    VelocitySync.Get(plr.whoAmI, plr.velocity).Send();
            }
            base.OnEndAttack();
        }

        public override void OnAttack()
        {
            if (Owner is Player plr)
            {
                plr.GetModPlayer<MatterRecordPlayer>().strengthOfShake += 2f / (1f + TimerMax / 30f);
                plr.GetModPlayer<MatterRecordPlayer>().ultraFallEnable = true;
                plr.noKnockback = true;
            }
            var rand = Main.rand.NextFloat(0.25f, 0.5f);
            for (int k = 0; k < 15; k++)
            {
                var vec = ((k * MathHelper.TwoPi / 15f).ToRotationVector2() * 6 * new Vector2(rand, 1)).RotatedBy(Rotation);
            }
            if (current != null)
            {
                current.timeLeft = (byte)MathHelper.Lerp(current.timeLeftMax, 0, Utils.GetLerpValue(0.25f, 1, Factor, true));
                current.xScaler = 2 + Owner.velocity.Length() / 32;
                current.scaler = StandardInfo.VertexStandard.scaler * ModifyData.Size * OffsetSize / 3 * 4f * current.xScaler;
                current.center = Owner.Center - Rotation.ToRotationVector2() * current.scaler * .5f;
                current.rotation = Rotation;
                current.negativeDir = Flip;
            }

            // 冲锋碰撞弹幕摧毁 + 恢复生命 + 连击
            EraseProjectilesAndHeal();

            base.OnAttack();
        }

        public override void OnStartSingle()
        {
            _noMovement = false;
            KValue = 1f;
            _wingTimeRestored = false;
            _comboAdded = false;

            if (Owner is Player plr)
            {
                var mplr = plr.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
                if (mplr.DashCoolDown > 0)
                {
                    Projectile.Kill();
                    return;
                }
                if (plr.whoAmI == Main.myPlayer)
                {
                    int windDamage = (int)(Projectile.damage * 0.2f);
                    if (windDamage < 1) windDamage = 1;
                    var proj = Projectile.NewProjectileDirect(Projectile.GetSource_FromThis(), Main.MouseWorld, default, ModContent.ProjectileType<WindMill>(), windDamage, Projectile.knockBack, Projectile.owner);
                }
            }
            base.OnStartSingle();
        }

        public override void OnStartAttack()
        {
            SoundEngine.PlaySound(SoundID.Item92, Owner.Center);
            originVelocity = Owner.velocity;

            if (windMill != null)
            {
                windMill.Projectile.ai[0] = 10;
                windMill.Projectile.netUpdate = true;
                NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, windMill.Projectile.whoAmI);
            }

            if (Owner is Player plr && plr.whoAmI == Main.myPlayer)
            {
                var mplr2 = plr.GetModPlayer<DonQuijoteDeLaManchaPlayer>();

                _noMovement = plr.controlDown;

                if (!_noMovement)
                {
                    var adder = targetedVector.SafeNormalize(default) * (1200 / TimerMax + 45);
                    Owner.velocity += adder;
                    var scaler = ((Main.MouseWorld - plr.Center).Length()) / 1440 + 1 / 6f - .1f;
                    Owner.velocity *= scaler;
                    plr.fallStart = (int)(plr.position.Y / 16f);
                    if (Main.netMode is NetmodeID.MultiplayerClient)
                        VelocitySync.Get(plr.whoAmI, plr.velocity).Send();
                }

                mplr2.NextHitImmune = true;
                mplr2.Dashing = true;

                // ★ 设置全分组无敌
                foreach (int cooldownID in ImmunityHelper.GetAllImmunityCooldownIDs())
                {
                    plr.AddImmuneTime(cooldownID, TimerMax + 5);
                }
                // 保留通用免疫（可选）
                plr.immune = true;
                plr.immuneTime = TimerMax + 5;

                var maxT = 60;
                if (mplr2.itemDefinition != null && mplr2.itemDefinition.Type > 0)
                    maxT = new Item(mplr2.itemDefinition.Type).useAnimation;
                mplr2.DashCoolDown = maxT < 30 ? 6 * maxT + 300 : 12 * maxT + 120;
                mplr2.DashCoolDownMax = mplr2.DashCoolDown;
                mplr2.startPoint = plr.Center;
                mplr2.SendSyncAI();
            }
        }

        public void HandleHit(Entity victim, int damageDone)
        {
            var player = Owner as Player;
            if (player == null) return;
            var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();

            if (DonQuijoteProgression.Tier7_HitRestoreWing && !_wingTimeRestored && player.wingTimeMax > 0)
            {
                player.wingTime += 1f;
                if (player.wingTime > player.wingTimeMax)
                    player.wingTime = player.wingTimeMax;
                _wingTimeRestored = true;
            }

            if (!_comboAdded && mplr.TryAddCombo())
                _comboAdded = true;
        }

        private void EraseProjectilesAndHeal()
        {
            if (!DonQuijoteProgression.Tier12_DashEraseHealCombo)
                return;

            Player player = Owner as Player;
            if (player == null) return;
            var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                // 只认真正的敌方弹幕：hostile 才代表「会伤害玩家」。
                // 只看 !friendly 会把中立/装饰弹幕一起吃掉。
                if (!p.active || p.friendly || !p.hostile) continue;
                if (!p.Hitbox.Intersects(player.Hitbox)) continue;

                if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    WindMillEraseSync.Get(i).Send();
                    p.Kill();
                }
                else
                {
                    WindMill.KillProjectile(p);
                    player.Heal(5);
                }
            }
        }

        private UltraStab current;
    }

    private class DonQuijoteDeLaManchaStab : RapidlyStabInfo
    {
        private int hitCount = 0;
        private bool _wingTimeRestored;
        private bool _comboAdded;

        public override void OnHitEntity(Entity victim, int damageDone, object[] context)
        {
            base.OnHitEntity(victim, damageDone, context);
            if (Owner is Player player)
            {
                damageDone /= Math.Clamp(player.GetWeaponDamage(player.HeldItem), 1, int.MaxValue);
                var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
                if (victim is NPC npc && npc.CanBeChasedBy())
                {
                    hitCount++;
                    if (DonQuijoteProgression.Tier6_StabReduceCooldown)
                    {
                        mplr.DashCoolDown -= hitCount switch
                        {
                            1 => 10,
                            2 => 5,
                            3 => 3,
                            4 => 1,
                            5 => 1,
                            _ => 0
                        };
                        if (mplr.DashCoolDown < 0)
                            mplr.DashCoolDown = 0;
                    }
                }
            }
            float delta = Main.rand.NextFloat(0.85f, 1.15f) * damageDone;
            for (int n = 0; n < 30 * delta * (StandardInfo.dustAmount + .2f); n++)
                MiscMethods.FastDust(victim.Center + Main.rand.NextVector2Unit() * Main.rand.NextFloat(0, 16f), Main.rand.NextVector2Unit() * Main.rand.NextFloat(Main.rand.NextFloat(0, 8), 16), StandardInfo.standardColor);

            if (Owner is Player player2 && DonQuijoteProgression.Tier7_HitRestoreWing && !_wingTimeRestored && player2.wingTimeMax > 0)
            {
                player2.wingTime += 1f;
                if (player2.wingTime > player2.wingTimeMax)
                    player2.wingTime = player2.wingTimeMax;
                _wingTimeRestored = true;
            }

            if (Owner is Player player3 && !_comboAdded)
            {
                var mplr = player3.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
                if (mplr.TryAddCombo())
                    _comboAdded = true;
            }

            HandleHit(victim, damageDone);
        }

        public override void OnEndSingle()
        {
            if (Projectile.owner != Main.myPlayer) return;
            if (Owner is Player player && player.controlUp && DonQuijoteProgression.Tier4_StabDRAndMove)
            {
                Vector2 mouseDir = (Main.MouseWorld - player.Center).SafeNormalize(default);
                if (mouseDir != Vector2.Zero)
                {
                    player.velocity += mouseDir * 9;
                    if (player.velocity.Length() > 12)
                        player.velocity = player.velocity.SafeNormalize(default) * 12;
                    player.fallStart = (int)(player.position.Y / 16f);
                    if (Main.netMode is NetmodeID.MultiplayerClient)
                        VelocitySync.Get(player.whoAmI, player.velocity).Send();
                }
            }
            base.OnEndSingle();
        }

        public override void OnStartSingle()
        {
            hitCount = 0;
            _wingTimeRestored = false;
            _comboAdded = false;
            base.OnStartSingle();
        }

        public override void UpdateStatus(bool triggered)
        {
            base.UpdateStatus(triggered);
            if (Owner is Player plr && DonQuijoteProgression.Tier4_StabDRAndMove)
            {
                var mplr = plr.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
                mplr.pendingEndurance = 5;
            }
        }

        public override void OnEndAttack()
        {
            SoundEngine.PlaySound(SoundID.Item96 with { Volume = 0.5f * SoundID.Item96.Volume }, Owner.Center);
            base.OnEndAttack();
        }

        private void HandleHit(Entity victim, int damageDone) { }
    }

    private class Throwing : MeleeAction
    {
        public override void NetReceive(BinaryReader reader)
        {
            base.NetReceive(reader);
            Timer = reader.ReadInt16();
            TimerMax = reader.ReadInt16();
            _realPosition = reader.ReadVector2();
            Counter = reader.ReadByte();
            _kickTimer = reader.ReadInt16();
            _reboundTimer = reader.ReadInt16();
            _reboundTarget = reader.ReadInt16();
            _reboundDir = reader.ReadVector2();
            _returningDirection = reader.ReadSingle();
            _reboundKicked = reader.ReadBoolean();
            _hitCount = reader.ReadByte();
            _cutTarget = reader.ReadInt16();
            _cutTimer = reader.ReadInt16();

        }
        public override void NetSend(BinaryWriter writer)
        {
            base.NetSend(writer);
            writer.Write((short)Timer);
            writer.Write((short)TimerMax);
            writer.WriteVector2(_realPosition);
            writer.Write((byte)Counter);
            writer.Write((short)_kickTimer);
            writer.Write((short)_reboundTimer);
            writer.Write((short)_reboundTarget);
            writer.WriteVector2(_reboundDir);
            writer.Write(_returningDirection);
            writer.Write(_reboundKicked);
            writer.Write((byte)_hitCount);
            writer.Write((short)_cutTarget);
            writer.Write((short)_cutTimer);

        }
        public override void UpdateStatus(bool triggered)
        {
            // 伤害阶段切换时清空连续命中计数，免得多段共享同一串衰减
            int damagePhase = DamagePhase;
            if (damagePhase != _lastDamagePhase)
            {
                _hitCount = 0;
                _lastDamagePhase = damagePhase;
            }

            // ---- 枪身判定弹幕只在收枪阶段存在：进入收枪时生成一次，离开收枪（切割/踢出/结束）就撤掉 ----
            if (Projectile.owner == Main.myPlayer)
            {
                if (IsReturning)
                {
                    if (!_probeSpawned)
                    {
                        _probeSpawned = true;
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Owner.Center, default,
                            ModContent.ProjectileType<DonQuijoteSpearProbe>(), 0, 0, Projectile.owner);
                    }
                }
                else
                {
                    _probeSpawned = false;
                }
            }

            // ---- 收枪途中：左键翻滚踢击（只用 owner 端结算，其它端靠同步） ----
            // 直接读 Main.mouseLeft 做上升沿：controlUseItem 在 itemAnimation=2 持续设置下不可靠，
            // 且投掷操作是"按住蓄力→松开投出"，投出后玩家容易继续按住，上升沿不触发
            if (Projectile.owner == Main.myPlayer)
            {
                TryStartKick(Main.mouseLeft);
                _wasUseItem = Main.mouseLeft;
            }

            if (_kickTimer > 0)
            {
                UpdateKickAnimation();
                _kickTimer--;
            }

            if (Factor > .8f)
            {
                Owner.direction = MathF.Abs(Rotation) < MathHelper.PiOver2 ? 1 : -1;
                Flip = Owner.direction == -1;
            }

            int point = TimerMax * 5 / 6;
            if (Timer == point && !triggered)
            {
                _realPosition = (CompositeArmRotation + MathHelper.PiOver2).ToRotationVector2() * 16f + Owner.Center;
                // SoundEngine.PlaySound(SoundID.Zombie104);
                SoundEngine.PlaySound(SoundID.DD2_FlameburstTowerShot with { Volume = .5f }, Owner.Center);
                Owner.velocity += new Vector2(0, -8f);
                if (!Main.dedServ)
                {
                    _stab = UltraStab.NewUltraStabOnDefaultCanvas(15, 1f, _realPosition);
                    _stab.ApplyStdValueToVtxEffect(StandardInfo);
                }
                Projectile.netUpdate = true;
            }
            // 踢击、再投出、旋转切割期间冻结收枪计时：位置由各自的状态接管
            // 收枪匀速阶段（Factor<0.3）：长枪未到达玩家时也冻结 Timer，
            // 否则玩家跑远后 Timer 先归 0 动作强制结束，长枪闪现到手里
            // （不设兜底强制放行——超过宽限期后靠持续加速保证追上，不闪现）
            bool returnChasing = Factor < 0.3f && _cutTimer <= 0 && _reboundTimer <= 0
                                 && (Owner.Center - _realPosition).Length() > ReturnSpeed;
            if (returnChasing)
                _returnChaseTimer++;
            else
                _returnChaseTimer = 0;

            if ((Timer != point || !triggered) && _kickTimer <= 0 && _reboundTimer <= 0 && _cutTimer <= 0 && !returnChasing)
            {
                Timer--;
            }
            if (Owner is Player plr)
            {
                plr.itemTime = 2;
                plr.itemAnimation = 2;
                plr.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, CompositeArmRotation);
                if (Factor > .83f)
                {
                    if (plr.whoAmI == Main.myPlayer)
                    {
                        float rotation = (Main.MouseWorld - Owner.Center).ToRotation();
                        if (rotation != Rotation)
                        {
                            Rotation = rotation;
                            Projectile.netUpdate = true;
                        }
                    }


                    float factor = Utils.GetLerpValue(1, .83f, Factor);
                    plr.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, MathHelper.Pi / 3f * -plr.direction * MathHelper.SmoothStep(0, 1, factor));
                }
                else
                {
                    float factor = Utils.GetLerpValue(.83f, .8f, Factor, true);
                    plr.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, MathHelper.Pi / 3f * -plr.direction * MathHelper.SmoothStep(1, -1.5f, factor));

                    if (Factor > .8f)
                    {
                        float factor2 = Utils.GetLerpValue(.83f, .8f, Factor, true);
                        var rotation = (MathHelper.Lerp(-0.05f, .65f, factor2) + .5f) % 1 - .5f;

                        plr.GetModPlayer<TheManInTheHighCastlePlayer>().Rotation = rotation * MathHelper.TwoPi * Owner.direction;
                        plr.GetModPlayer<TheManInTheHighCastlePlayer>().UseRotation = true;
                    }

                    if (_cutTimer > 0)
                        UpdateCutProcess();
                    else if (Factor > ReturnStartFactor)
                        UpdateRealPosition_ThrowingProcess();
                    else if (_reboundTimer > 0)
                        UpdateRealPosition_ReboundProcess();
                    else
                        UpdateRealPosition_ReturningProcess();

                }
            }

            if (!_tileCollided && Factor < .83f && Factor > .6f)
            {
                Vector2 dir = (Rotation + OffsetRotation + MathHelper.PiOver2).ToRotationVector2();
                Vector2 ndir = new Vector2(-dir.Y, dir.X);
                for (int n = 0; n < 4; n++)
                {
                    Dust.NewDustPerfect(
                        _realPosition + ndir * n * 16 + dir * 4 * n,
                        DustID.TheDestroyer,
                        dir * 4).noGravity = true;

                    Dust.NewDustPerfect(
                        _realPosition + ndir * n * 16 - dir * 4 * n,
                        DustID.TheDestroyer,
                        dir * -4).noGravity = true;
                }

            }
        }
        public override void OnActive()
        {
            // 强制把投掷时长写进 standardTimer：OnActive 在 MeleeAction.Update 里先于
            // TimerMax = standardTimer * TimeScaler / CounterMax 调用，这里不设的话，
            // 从普通挥砍中途切到投掷时 standardTimer 还是挥砍的小值（UpdateStandardInfo
            // 的条件 is null or Throwing 在 CurrentElement 还是 CustomSwooshInfo 时不满足），
            // 导致 TimerMax 只有十几帧、长枪飞速飞出返回
            StandardInfo.standardTimer = ThrowDuration;

            _tileCollided = false;
            _stab = null;
            _swoosh = null;
            _kickTimer = 0;
            _reboundTimer = 0;
            _hitCount = 0;
            _reboundKicked = false;
            _reboundTarget = -1;
            _wasUseItem = false;
            _cutTimer = 0;
            _cutTarget = -1;
            _probeSpawned = false;
            _returnChaseTimer = 0;

            _realPosition = Owner.Center;

            base.OnActive();
        }
        public override void Draw(SpriteBatch spriteBatch, Texture2D texture)
        {
            base.Draw(spriteBatch, texture);
        }
        public override CustomVertexInfo[] GetWeaponVertex(Texture2D texture, float alpha)
        {
            return base.GetWeaponVertex(texture, alpha);
        }
        /// <summary>是否处于收枪阶段：枪身的判定弹幕只在这期间存在，翻滚踢也才判定得到。</summary>
        public bool IsReturning => _cutTimer <= 0 && _reboundTimer <= 0 && Factor <= ReturnStartFactor;

        /// <summary>是否正在敌怪身上旋转切割，给外层判断命中冷却用。</summary>
        public bool CutActive => _cutTimer > 0;

        public override bool Attacktive => _reboundTimer > 0 || _cutTimer > 0 || Factor < 0.83f;

        /// <summary>伤害阶段：0 = 投出飞行，1 = 旋转返回，2 = 踢出飞行 / 贴脸旋转。</summary>
        private int DamagePhase
        {
            get
            {
                if (_cutTimer > 0 || _reboundTimer > 0) return 2;
                // 已经钉在物块上：这一段已经不是「投出飞行」了，按收枪前的低倍率算，
                // 否则停在原地等收枪的那二十来帧会一直按投出的高倍率打周围的敌怪
                if (_tileCollided || Factor <= ReturnStartFactor) return 1;
                return 0;
            }
        }

        /// <summary>当前阶段的伤害倍率：投出高，旋转返回低，踢出和贴脸旋转是旋转返回的 1.5 倍。</summary>
        private float CurrentPhaseDamage => DamagePhase switch
        {
            2 => ReboundDamage,
            0 => ThrowDamage,
            _ => ReturnDamage,
        };

        /// <summary>按阶段给倍率；同一阶段里连续命中按 <see cref="MultiHitDecay"/> 衰减。</summary>
        public override float OffsetDamage => CurrentPhaseDamage * MathF.Pow(MultiHitDecay, _hitCount);

        public override float CompositeArmRotation
        {
            get
            {
                // 整个收枪阶段（Factor < ReturnStartFactor）手臂朝玩家方向，不跟随枪身自转，
                // 否则返回过渡段 Rotation += SpinSpeed 会让手臂一直转圈
                if (Factor < ReturnStartFactor)
                {
                    return MathHelper.Lerp(field, _targetRotation - MathHelper.PiOver2, 0.9f);
                }
                float offset;
                if (Factor > 0.83f)
                {
                    float factor = Utils.GetLerpValue(1, .83f, Factor);
                    offset = MathHelper.SmoothStep(0, -2 * Owner.direction, factor * factor);
                }
                else
                {
                    float factor = Utils.GetLerpValue(.83f, .8f, Factor, true);
                    offset = MathHelper.SmoothStep(-2 * Owner.direction, 0, factor * factor);
                }
                field = offset + Rotation - MathHelper.PiOver2;
                return field;
            }
        }

        private Vector2 _realPosition;
        private bool _tileCollided;
        private float _returningDirection = 0;
        private float _targetRotation;
        private static readonly float[] distanceSampler = new float[3];

        private UltraStab _stab;
        private UltraSwoosh _swoosh;
        private float _oldRotation;

        #region 投掷强化（光之女皇）：收枪途中翻滚踢击，把枪再踢出去

        // 数值都集中在这里，手感要调就改这一段

        // ---- 位移速度（投出是距离系数，踢出是像素/帧；都沿用初始版本的数值） ----
        private const float ThrowSpeedScale = 12000f; // 投出速度（初始版本的距离系数）
        private const float ReturnSpeed = 24f;       // 收枪返回速度（像素/帧，匀速），让玩家能预判踢击时机
        private const float ReboundStartSpeed = 24f;  // 踢出瞬间速度
        private const float ReboundEndSpeed = 24f;     // 踢出末速
        private const float ReturnStartFactor = .6f;  // 收枪阶段从动作的几成处开始（165 帧时约 99 帧）：越大收枪越慢，投出阶段也越短

        /// <summary>投掷动作的总时长（帧）。与 UpdateStandardInfo 里的 165 保持一致。</summary>
        private const int ThrowDuration = 165;

        // ---- 自转与旋转光弧：踢出飞行 / 贴脸切割两段共用（收枪用它自己的插值旋转） ----
        private const float SpinSpeed = 1f;         // 自转（弧度/帧，0.75 ≈ 每秒 7.2 圈）
        private const float SwooshRadius = 96f;       // 旋转光弧半径

        private const int KickCooldown = 100;         // 踢击冷却（帧）：一次收枪基本只有一脚的机会
        private const int ReboundDuration = 60;       // 再次踢出的旋转飞行时长
        // ---- 伤害倍率（都以继承武器的伤害 1 为基准） ----
        // 投出飞行：高倍率
        private const float ThrowDamage = 4f;
        // 旋转返回：低倍率
        private const float ReturnDamage = 1f;
        // 踢出飞行 / 贴脸旋转：旋转返回的 1.5 倍
        private const float ReboundDamage = ReturnDamage * 1.5f;
        // 同一阶段里连续命中的衰减，直接沿用挥砍/突刺的 0.75。
        private const float MultiHitDecay = .75f;

        // ---- 切割的打击感 ----
        private const float CutShakePerFrame = .05f;     // 切割期间每帧的持续小震
        private const float CutShakePerHit = .3f;        // 每切中一下的脉冲震
        private const float ReboundHomingTurn = .08f; // 每帧朝目标转向的比例

        // ---- 收枪返回：匀速飞回时若玩家跑远，Timer 会在长枪到位前归 0 导致闪现 ----
        // 前 ReturnChaseGrace 帧（2 秒）保持匀速让玩家能预判踢击时机；
        // 超过后每秒速度 ×ReturnChaseAccel 持续加速，保证最终能追上（不闪现、不无限追）
        private const int ReturnChaseGrace = 120;      // 匀速宽限期（帧）
        private const float ReturnChaseAccel = 1.25f;  // 宽限期后每秒加速倍率（1.15 = 每秒快 15%）

        // ---- 踢出的长枪：撞到目标后贴脸旋转切割 ----
        private const float CutTriggerRange = 56f;    // 离敌怪多近就开始切割（会再加上敌怪半宽）
        private const int CutDuration = 50;           // 旋转切割时长（帧）
        internal const int CutHitCooldown = 12;       // 切割期间同一目标的命中间隔（帧）

        private int _kickTimer;            // 踢击动作剩余帧数
        private bool _reboundKicked;       // 这一脚是否已经踢中，防止一脚结算多次
        private int _reboundTimer;         // 再投出（旋转飞行）剩余帧数
        private int _hitCount;             // 当前阶段已经命中几次，用于伤害衰减
        private int _lastDamagePhase = -1; // 上一帧的伤害阶段，用来在切换时清空连续命中计数
        private int _reboundTarget = -1;   // 再投出追踪的 NPC 下标，-1 表示没有目标
        private Vector2 _reboundDir = Vector2.UnitX;
        private bool _wasUseItem;          // 上一帧的左键状态，用来取按下瞬间
        private bool _probeSpawned;        // 这一轮收枪有没有生成枪身判定弹幕

        private int _cutTarget = -1;       // 正在切割的 NPC 下标
        private int _cutTimer;             // 旋转切割剩余帧数
        private int _returnChaseTimer;     // 收枪匀速追击已持续的帧数，用于兜底防闪现/防无限追

        #endregion

        private void UpdateRealPosition_ThrowingProcess()
        {
            if (_tileCollided) return;



            const float x0 = 0.03f / 0.83f;
            const float y0 = x0 / (2.0f - x0);

            const float k0 = 2 * y0 / x0;
            const float p0 = k0 * .5f / x0;

            float factor = Utils.GetLerpValue(.83f, 0, Factor, true);
            float factor2 = factor < x0 ? p0 * factor * factor : k0 * factor - y0;

            float rfactor = Utils.GetLerpValue(.83f, 0, (fTimer + 1f) / TimerMax, true);
            float rfactor2 = rfactor < x0 ? p0 * rfactor * rfactor : k0 * rfactor - y0;

            float distanceMax = (factor2 - rfactor2) * ThrowSpeedScale;
            Vector2 unit = (Rotation + OffsetRotation).ToRotationVector2();
            Vector2 prevPos = _realPosition;
            Collision.LaserScan(prevPos, unit, 2, distanceMax, distanceSampler);
            float distance = (distanceSampler[0] + distanceSampler[1] + distanceSampler[2]) * .3333f;
            _realPosition = prevPos + unit * distance;
            if (distance / distanceMax < 0.98f)
            {
                _tileCollided = true;
                SoundEngine.PlaySound(SoundID.DD2_BetsysWrathImpact with { Volume = 2 }, _realPosition);
                var delta = _realPosition - prevPos;
                var uvelocity = unit * 100;
                for (int n = 0; n < 10; n++)
                {
                    Collision.HitTiles(_realPosition, delta, 4, 4);
                    for (int u = 0; u < 4; u++)
                        Dust.NewDustPerfect(
                            _realPosition,
                            DustID.TheDestroyer,
                            -uvelocity * (.25f + u * .2f) + Main.rand.NextVector2Unit() * Main.rand.NextFloat(5 - u),
                            0,
                            default,
                            Main.rand.NextFloat(2)).noGravity = true;
                }
            }
            Vector2 dir = new Vector2(-unit.Y, unit.X);
            Vector2 ndir = unit;

            Vector2 v1 = ndir * distance * .5f;
            for (int n = 0; n < 2; n++)
            {
                Dust.NewDustPerfect(
                    _realPosition + (-v1 + dir * 4) * n,
                    DustID.TheDestroyer,
                    dir * 4, Scale: 0.5f).noGravity = true;

                Dust.NewDustPerfect(
                    _realPosition + (-v1 - dir * 4) * n,
                    DustID.TheDestroyer,
                    dir * -4, Scale: 0.5f).noGravity = true;

                Dust.NewDustPerfect(
                    _realPosition,
                    DustID.TheDestroyer,
                    -ndir * 4 * (n + 2), Scale: 0.5f).noGravity = true;
            }

            if (_stab is { } stab)
            {
                stab.timeLeft = 15;
                stab.center = _realPosition - unit * 240;
                stab.scaler = 600;
                stab.rotation = Rotation + OffsetRotation;
                stab.xScaler = 8;
            }
        }
        private void UpdateRealPosition_ReturningProcess()
        {
            if (Factor < 0.3f)
            {
                // 位置：匀速朝玩家移动，让玩家能预判长枪到达时机来踢击
                // 超过宽限期（2秒）仍没追上时，每秒速度 ×1.15 持续加速，保证最终追上不闪现
                float speed = ReturnSpeed;
                if (_returnChaseTimer > ReturnChaseGrace)
                {
                    float secondsOver = (_returnChaseTimer - ReturnChaseGrace) / 60f;
                    speed *= MathF.Pow(ReturnChaseAccel, secondsOver);
                }
                Vector2 toPlayer = Owner.Center - _realPosition;
                float dist = toPlayer.Length();
                if (dist > speed)
                {
                    _realPosition += toPlayer * (speed / dist);
                }
                else
                {
                    // 到位：立即结束返回阶段，不在玩家身上空转才收枪
                    _realPosition = Owner.Center;
                    Timer = 0;
                    Projectile.netUpdate = true;
                }

                var target = Owner.Center - _realPosition;
                if (target != Vector2.Zero)
                    _targetRotation = MathHelper.Lerp(_targetRotation, target.ToRotation(), 0.2f);

                if (_returningDirection == 0)
                    _returningDirection = Math.Sign((Owner.Center - _realPosition).X);

                // 旋转：匀速自转，与踢出飞行/切割阶段统一（SpinSpeed）
                _oldRotation = Rotation;
                Rotation += SpinSpeed * (_returningDirection == 0 ? 1 : _returningDirection);

                if (Timer == 0)
                {
                    Rotation %= MathHelper.TwoPi;
                    _oldRotation = Rotation;
                }
                if (!Main.dedServ)
                {
                    if (_swoosh == null || _swoosh.timeLeft <= 0)
                    {
                        _swoosh = UltraSwoosh.NewUltraSwooshOnDefaultCanvas(15, SwooshRadius, _realPosition, (-_returningDirection, 0));
                        _swoosh.ApplyStdValueToVtxEffect(StandardInfo);
                    }
                    _swoosh.timeLeft = 15;
                    _swoosh.center = _realPosition;
                    _swoosh.rotation = Rotation;
                    _swoosh.angleRange = ((_oldRotation - Rotation) * 2, 0);
                }
            }
            else
            {
                float factor = Utils.GetLerpValue(0.6f, 0.3f, Factor, true);

                _realPosition -= (OffsetRotation + Rotation).ToRotationVector2() * 8 * (1 - factor) * factor;

                // 全程保持旋转：这段减速回摆过渡也持续自转，和匀速返回/再投出/切割统一，
                // 否则再投出飞行结束交还收枪后，Factor 从 0.6 到 0.3 这半秒长矛会停转
                var toPlayer = Owner.Center - _realPosition;
                if (toPlayer != Vector2.Zero)
                    _targetRotation = MathHelper.Lerp(_targetRotation, toPlayer.ToRotation(), 0.2f);
                if (_returningDirection == 0)
                    _returningDirection = Math.Sign(toPlayer.X);
                _oldRotation = Rotation;
                Rotation += SpinSpeed * (_returningDirection == 0 ? 1 : _returningDirection);
                if (!Main.dedServ)
                {
                    if (_swoosh == null || _swoosh.timeLeft <= 0)
                    {
                        _swoosh = UltraSwoosh.NewUltraSwooshOnDefaultCanvas(15, SwooshRadius, _realPosition, (-_returningDirection, 0));
                        _swoosh.ApplyStdValueToVtxEffect(StandardInfo);
                    }
                    _swoosh.timeLeft = 15;
                    _swoosh.center = _realPosition;
                    _swoosh.rotation = Rotation;
                    _swoosh.angleRange = ((_oldRotation - Rotation) * 2, 0);
                }
            }
        }

        /// <summary>
        /// 踢出的枪撞到目标：贴上去开始旋转切割。
        /// </summary>
        private void StartCut(NPC npc)
        {
            _cutTimer = CutDuration;
            _hitCount = 0;
            _cutTarget = npc.whoAmI;
            _reboundTimer = 0;
            _reboundTarget = -1;
            _realPosition = npc.Center;
            // 不自转方向原地重算：保持飞行时的转向，贴上去的时候不会突然反着转
            if (_returningDirection == 0)
                _returningDirection = 1;
            _swoosh = null;
            Projectile.netUpdate = true;
        }

        /// <summary>
        /// 贴着敌怪转圈切割：位置每帧跟住目标，计时冻结，结束时交还给收枪。
        /// </summary>
        private void UpdateCutProcess()
        {
            _cutTimer--;

            NPC npc = null;
            bool valid = _cutTarget >= 0 && _cutTarget < Main.maxNPCs;
            if (valid)
            {
                npc = Main.npc[_cutTarget];
                valid = npc.active && npc.CanBeChasedBy();
            }

            if (valid)
            {
                _realPosition = npc.Center;

                _oldRotation = Rotation;
                Rotation += SpinSpeed * (_returningDirection == 0 ? 1 : _returningDirection);

                // 切割期间的持续高频小震
                if (Projectile.owner == Main.myPlayer && !Main.dedServ)
                    Main.LocalPlayer.GetModPlayer<MatterRecordPlayer>().strengthOfShake += CutShakePerFrame;

                for (int n = 0; n < 2; n++)
                    Dust.NewDustPerfect(npc.Center + Main.rand.NextVector2Unit() * npc.width * .5f, DustID.TheDestroyer,
                        Main.rand.NextVector2Unit() * Main.rand.NextFloat(2, 6), Scale: .7f).noGravity = true;

                if (!Main.dedServ)
                {
                    if (_swoosh == null || _swoosh.timeLeft <= 0)
                    {
                        _swoosh = UltraSwoosh.NewUltraSwooshOnDefaultCanvas(15, SwooshRadius, _realPosition, (-_returningDirection, 0));
                        _swoosh.ApplyStdValueToVtxEffect(StandardInfo);
                    }
                    _swoosh.timeLeft = 15;
                    _swoosh.center = _realPosition;
                    _swoosh.rotation = Rotation;
                    _swoosh.angleRange = ((_oldRotation - Rotation) * 2, 0);
                }
            }
            else
            {
                _cutTimer = 0;
            }

            if (_cutTimer <= 0)
            {
                _cutTimer = 0;
                _cutTarget = -1;
                Rotation %= MathHelper.TwoPi;
                _oldRotation = Rotation;
                // 切完接着收枪，给足一整段回程
                Timer = (int)(TimerMax * ReturnStartFactor);
                Projectile.netUpdate = true;
            }
        }

        /// <summary>点到线段的距离，用来判断这一帧的位移有没有扫过目标。</summary>
        private static float DistanceToSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float lengthSquared = ab.LengthSquared();
            if (lengthSquared < .0001f)
                return Vector2.Distance(a, p);
            float t = MathHelper.Clamp(Vector2.Dot(p - a, ab) / lengthSquared, 0f, 1f);
            return Vector2.Distance(a + ab * t, p);
        }

        /// <summary>
        /// 再投出的旋转飞行：朝目标追踪，位置由自己积分，不看 <see cref="MeleeAction.Factor"/>。
        /// </summary>
        private void UpdateRealPosition_ReboundProcess()
        {
            float factor = 1f - _reboundTimer / (float)ReboundDuration;
            _reboundTimer--;

            NPC target = null;
            if (_reboundTarget >= 0 && _reboundTarget < Main.maxNPCs)
            {
                NPC npc = Main.npc[_reboundTarget];
                if (npc.active && npc.CanBeChasedBy())
                {
                    target = npc;
                    Vector2 want = (npc.Center - _realPosition).SafeNormalize(_reboundDir);
                    _reboundDir = Vector2.Lerp(_reboundDir, want, ReboundHomingTurn).SafeNormalize(want);
                }
                else
                {
                    _reboundTarget = -1;
                }
            }

            Vector2 prevPos = _realPosition;
            _realPosition += _reboundDir * MathHelper.Lerp(ReboundStartSpeed, ReboundEndSpeed, factor);

            // 和收枪时同一套旋转：绕自身狂转
            _oldRotation = Rotation;
            Rotation += SpinSpeed * _returningDirection;

            // 撞到追踪目标就贴上去，转圈切一段时间
            if (target != null && DistanceToSegment(prevPos, _realPosition, target.Center) <= CutTriggerRange + target.width * .5f)
            {
                StartCut(target);
                return;
            }

            if (_reboundTimer <= 0)
            {
                Rotation %= MathHelper.TwoPi;
                _oldRotation = Rotation;
                // 交还给普通收枪：从 0.6 起，也就是完整走一遍收枪
                Timer = (int)(TimerMax * ReturnStartFactor);
                Projectile.netUpdate = true;
                return;
            }

            for (int n = 0; n < 2; n++)
                Dust.NewDustPerfect(_realPosition + Main.rand.NextVector2Unit() * 20, DustID.TheDestroyer,
                    -_reboundDir * Main.rand.NextFloat(2, 6), Scale: .6f).noGravity = true;

            if (!Main.dedServ)
            {
                if (_swoosh == null || _swoosh.timeLeft <= 0)
                {
                    _swoosh = UltraSwoosh.NewUltraSwooshOnDefaultCanvas(15, SwooshRadius, _realPosition, (-_returningDirection, 0));
                    _swoosh.ApplyStdValueToVtxEffect(StandardInfo);
                }
                _swoosh.timeLeft = 15;
                _swoosh.center = _realPosition;
                _swoosh.rotation = Rotation;
                _swoosh.angleRange = ((_oldRotation - Rotation) * 2, 0);
            }
        }

        /// <summary>
        /// 收枪途中按下左键：发动翻滚踢（有冷却）。动作直接复用投掷时的那一套翻滚。
        /// </summary>
        private void TryStartKick(bool useItem)
        {
            bool justPressed = useItem && !_wasUseItem;
            if (!justPressed) return;
            if (!DonQuijoteProgression.Tier10_SpearUpgrade) return;
            if (_kickTimer > 0 || _reboundTimer > 0) return;
            if (Factor > ReturnStartFactor) return; // 枪还没开始往回飞
            if (Owner is not Player plr || plr.dead) return;

            var mplr = plr.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
            if (mplr.KickCoolDown > 0) return;

            mplr.KickCoolDown = KickCooldown;
            _kickTimer = KickDurationTicks;
            _reboundKicked = false;
            Projectile.netUpdate = true;

            SoundEngine.PlaySound(SoundID.Item1 with { Volume = .5f, Pitch = -.4f }, plr.Center);

            // 和投掷投出时一样往上跳一截，翻滚动作才和投掷起手一致
            plr.velocity += new Vector2(0, -8f);
            if (Main.netMode == NetmodeID.MultiplayerClient)
                VelocitySync.Get(plr.whoAmI, plr.velocity).Send();

            Vector2 foot = plr.Center + new Vector2(plr.direction * 30f, 8f);
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), foot, default,
                ModContent.ProjectileType<DonQuijoteKickRoll>(), 0, 0, Projectile.owner);

            for (int n = 0; n < 8; n++)
                Dust.NewDustPerfect(foot, DustID.Smoke,
                    new Vector2(plr.direction * Main.rand.NextFloat(1f, 3f), Main.rand.NextFloat(-1.5f, .5f)), Scale: 1.2f);
        }

        private void UpdateKickAnimation()
        {
            if (Owner is not Player plr) return;

            // 和投掷起手是同一段翻滚
            float factor = 1f - _kickTimer / (float)KickDurationTicks;
            float rotation = (MathHelper.Lerp(-0.05f, .65f, factor) + .5f) % 1 - .5f;
            var tmhcp = plr.GetModPlayer<TheManInTheHighCastlePlayer>();
            tmhcp.Rotation = rotation * MathHelper.TwoPi * plr.direction;
            tmhcp.UseRotation = true;
        }

        /// <summary>
        /// 翻滚踢的判定弹幕撞到长枪后进来：让长枪带着旋转弹幕再飞出去。
        /// 碰撞本身由 <see cref="DonQuijoteKickRoll"/> 和 <see cref="DonQuijoteSpearProbe"/> 判定。
        /// </summary>
        internal void TryKickFromRoll(Projectile roll)
        {
            if (Projectile.owner != Main.myPlayer) return;
            if (_kickTimer <= 0) return;               // 只有踢击动作进行中才算数
            if (_reboundKicked || _reboundTimer > 0) return;
            if (Factor > ReturnStartFactor) return;    // 枪还没开始往回飞

            _reboundKicked = true;
            _reboundTimer = ReboundDuration;
            _hitCount = 0;
            _reboundTarget = FindReboundTarget();
            _swoosh = null; // 换一条新的旋转弹幕，和收枪那条不共用

            // 方向从枪身出发，优先朝目标，没目标就朝鼠标
            Vector2 impact = roll != null ? (roll.Center + _realPosition) * .5f : _realPosition;
            Vector2 fallback = (_realPosition - Owner.Center).SafeNormalize(Vector2.UnitX * Owner.direction);
            if (_reboundTarget >= 0)
                _reboundDir = (Main.npc[_reboundTarget].Center - _realPosition).SafeNormalize(fallback);
            else
                _reboundDir = (Main.MouseWorld - _realPosition).SafeNormalize(fallback);

            Rotation = _reboundDir.ToRotation();
            _oldRotation = Rotation;
            // 旋转方向在踢中时定死，飞行途中玩家转身也不会反转
            if (_returningDirection == 0)
                _returningDirection = Owner.direction == 0 ? 1 : Owner.direction;

            SoundEngine.PlaySound(SoundID.Item71 with { Volume = .8f, Pitch = .3f }, _realPosition);
            for (int n = 0; n < 20; n++)
                Dust.NewDustPerfect(impact + Main.rand.NextVector2Unit() * 24, DustID.TheDestroyer,
                    _reboundDir.RotatedByRandom(.8f) * Main.rand.NextFloat(4, 12)).noGravity = true;

            // 踢中这一脚本身也算一次连击动作
            if (Owner is Player kickPlayer)
                kickPlayer.GetModPlayer<DonQuijoteDeLaManchaPlayer>().TryAddCombo();

            Projectile.netUpdate = true;
        }

        private int FindReboundTarget()
        {
            int result = -1;
            float best = 1600f * 1600f;
            Vector2 center = Owner.Center;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || !npc.CanBeChasedBy()) continue;
                float distance = Vector2.DistanceSquared(npc.Center, center);
                if (distance >= best) continue;
                best = distance;
                result = i;
            }
            return result;
        }

        public override Vector2 OffsetCenter
        {
            get
            {
                if (_reboundTimer > 0)
                    return _realPosition - Owner.Center;
                if (Factor > 0.83f)
                {
                    return (CompositeArmRotation + MathHelper.PiOver2).ToRotationVector2() * 16f;
                }
                // 出手之后（含收枪、再投出）弹幕中心就是枪身位置，最后回到手上时正好是零偏移
                return _realPosition - Owner.Center;
            }
        }
        public override float OffsetRotation
        {
            get
            {
                if (Factor > 0.83f)
                {
                    float factor = Utils.GetLerpValue(1, .83f, Factor);
                    return MathHelper.SmoothStep(MathHelper.PiOver2, MathHelper.Pi / 12f, factor * factor) * -Owner.direction;
                }
                else
                {
                    return base.OffsetRotation;
                }
            }
        }
        public override Vector2 OffsetOrigin => new Vector2(0.2f, -0.2f);
        // 投出和贴脸旋转的枪身尺寸是固定的，不跟着武器大小变大变小
        public override bool UseWeaponScale => false;
        public override bool OwnerHitCheek => false;

        public override void OnHitEntity(Entity victim, int damageDone, object[] context)
        {
            base.OnHitEntity(victim, damageDone, context);

            // 投掷体系的命中都计入连击：每次命中延长连击时间，
            // 叠加次数仍由 TryAddCombo 内部的 ComboCooldown 限制，不会一发枪刷满
            if (Owner is Player comboPlayer)
                comboPlayer.GetModPlayer<DonQuijoteDeLaManchaPlayer>().TryAddCombo();

            if (_cutTimer > 0)
            {
                _hitCount++;
                // base.OnHitEntity 会把 localNPCHitCooldown 设成 TimerMax/2（≈82帧），
                // 切割/反弹是贴脸连转，必须用短冷却才能连续命中，覆盖回 CutHitCooldown
                Projectile.localNPCHitCooldown = CutHitCooldown;
                // 每切中一下来一记小脉冲，打击感靠它
                if (Projectile.owner == Main.myPlayer && !Main.dedServ)
                    Main.LocalPlayer.GetModPlayer<MatterRecordPlayer>().strengthOfShake += CutShakePerHit;
            }
            else if (_reboundTimer > 0)
            {
                _hitCount++;
                Projectile.localNPCHitCooldown = CutHitCooldown;
            }

            if (_cutTimer > 0 || _reboundTimer > 0)
                for (int n = 0; n < 12; n++)
                    Dust.NewDustPerfect(victim.Center + Main.rand.NextVector2Unit() * 16, DustID.TheDestroyer,
                        Main.rand.NextVector2Unit() * Main.rand.NextFloat(3, 9)).noGravity = true;
        }
        public override bool Collide(Rectangle rectangle)
        {
            // 贴在敌怪身上旋转切割：围着枪身画圈判定
            if (_cutTimer > 0)
                return Vector2.Distance(_realPosition, rectangle.Center()) < 90 + rectangle.Size().Length() * .5f;

            // 再投出的旋转弹幕：整个枪身绕自身转，按圆形判定
            if (_reboundTimer > 0)
                return Vector2.Distance(_realPosition, rectangle.Center()) < 90 + rectangle.Size().Length() * .5f;

            switch (Factor)
            {
                case < .83f and > 0.6f:
                    float point = 0;
                    Vector2 unit = (OffsetRotation + Rotation).ToRotationVector2();
                    return Collision.CheckAABBvLineCollision(
                        rectangle.TopLeft(),
                        rectangle.Size(),
                        _realPosition + unit * 80,
                        _realPosition - unit * 80,
                        32,
                        ref point);
                case <= 0.6f:
                    // 出手后的所有旋转段（原地旋转、匀速返回、减速回摆）全程有伤害：圆形判定
                    return Vector2.Distance(_realPosition, rectangle.Center()) < 90 + rectangle.Size().Length() * .5f;
            }
            return false;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using GameFramework;
using UnityEngine;
using UnityGameFramework.Runtime;

namespace MainGame
{
    public static partial class EntityExtension
    {
        #region 生成位置辅助

        /// <summary>
        /// 与车手在同一锚点生成时，自行车建议位置：沿车手朝向前方反方向偏移，减轻两具刚体重叠穿插。
        /// 若需分帧或更远距离生成，可传入自定义 <paramref name="backwardOffset"/> 或完全自行指定车辆坐标。
        /// </summary>
        public static Vector3 GetBikeSpawnPositionSeparatedFromCyclist(Vector3 cyclistPosition, Quaternion cyclistRotation, float backwardOffset = 0.75f)
        {
            if (backwardOffset == 0f)
            {
                return cyclistPosition;
            }

            return cyclistPosition + cyclistRotation * new Vector3(0f, 0f, -Mathf.Abs(backwardOffset));
        }

        /// <summary>
        /// 与车手在同一锚点生成时，自行车建议位置：沿车手朝向右侧偏移（自由模式等）。
        /// </summary>
        public static Vector3 GetBikeSpawnPositionToRightOfCyclist(Vector3 cyclistPosition, Quaternion cyclistRotation, float rightOffset = 1f)
        {
            if (rightOffset == 0f)
            {
                return cyclistPosition;
            }

            return cyclistPosition + cyclistRotation * new Vector3(Mathf.Abs(rightOffset), 0f, 0f);
        }

        #endregion

        #region 装备（Loadout）生成

        /// <summary>
        /// 按持久化装备仅生成车手实体。
        /// </summary>
        public static int SpawnCyclistFromLoadout(this EntityComponent entityComponent, Vector3 position, Quaternion rotation)
        {
            PlayerLoadoutExtension.EnsureDefaults();
            int tableId = PlayerLoadoutExtension.GetEquippedCyclistId();
            DRCyclist dr = GameEntry.DataTable.GetDataRow<DRCyclist>(tableId);
            if (dr == null)
            {
                dr = GameEntry.DataTable.GetDataRow<DRCyclist>(1);
                tableId = 1;
            }

            int entityId = CommonUtility.PermanentId;
            CyclistEntityData cyclistData = new CyclistEntityData(entityId, tableId);
            cyclistData.AssetName = dr.AssetName;
            cyclistData.Position = position;
            cyclistData.Rotation = rotation;
            entityComponent.ShowCyclist(cyclistData);
            return entityId;
        }

        /// <summary>
        /// 按配置表 id 生成车辆实体，不校验玩家是否已拥有该车。
        /// </summary>
        public static int SpawnBikeByTableId(this EntityComponent entityComponent, int tableId, Vector3 position, Quaternion rotation)
        {
            DRBike dr = GameEntry.DataTable.GetDataRow<DRBike>(tableId);
            if (dr == null)
            {
                dr = GameEntry.DataTable.GetDataRow<DRBike>(1);
                tableId = 1;
            }

            int entityId = CommonUtility.PermanentId;
            BikeControllerData bikeData = new BikeControllerData(entityId, tableId);
            bikeData.AssetName = dr.AssetName;
            bikeData.Position = position;
            bikeData.Rotation = rotation;
            entityComponent.showBike(bikeData);
            return entityId;
        }

        /// <summary>
        /// 按持久化装备仅生成车辆实体。
        /// </summary>
        public static int SpawnBikeFromLoadout(this EntityComponent entityComponent, Vector3 position, Quaternion rotation)
        {
            PlayerLoadoutExtension.EnsureDefaults();
            int tableId = PlayerLoadoutExtension.GetEquippedBikeId();
            DRBike dr = GameEntry.DataTable.GetDataRow<DRBike>(tableId);
            if (dr == null)
            {
                dr = GameEntry.DataTable.GetDataRow<DRBike>(1);
                tableId = 1;
            }

            int entityId = CommonUtility.PermanentId;
            BikeControllerData bikeData = new BikeControllerData(entityId, tableId);
            bikeData.AssetName = dr.AssetName;
            bikeData.Position = position;
            bikeData.Rotation = rotation;
            entityComponent.showBike(bikeData);
            return entityId;
        }

        #endregion

        #region 骑行相机

        /// <summary>
        /// 显示骑行相机（可无跟随目标）；角色就绪后调用 <see cref="BicycleCamera.SetFollowCyclist"/>。
        /// </summary>
        public static void ShowBicycleCamera(this EntityComponent entityComponent)
        {
            var camData = new BicycleCameraData(CommonUtility.PermanentId, 1000);
            camData.target = null;
            entityComponent.ShowEntity(typeof(BicycleCamera), Constant.EntityGroup.Camera, AssetUtility.GetOtherAsset("BicycleCamera"), Constant.AssetPriority.Bicycle, camData);
        }

        /// <summary>
        /// 显示骑行跟随相机并指定初始跟随点（车手或车身）。
        /// </summary>
        public static void ShowBicycleCamera(this EntityComponent entityComponent, Transform followTarget)
        {
            var camData = new BicycleCameraData(CommonUtility.PermanentId, 1000)
            {
                target = followTarget
            };
            entityComponent.ShowEntity(typeof(BicycleCamera), Constant.EntityGroup.Camera, AssetUtility.GetOtherAsset("BicycleCamera"), Constant.AssetPriority.Bicycle, camData);
        }

        public static void ShowBicycleCamera(this EntityComponent entityComponent, Entity bicycleEntity)
        {
            if (bicycleEntity == null)
            {
                return;
            }

            ShowBicycleCamera(entityComponent, bicycleEntity.transform);
        }

        #endregion

        #region 跳跃蓄力条

        public static void ShowJumpChargeBar(this EntityComponent entityComponent, JumpChargeBarEntityData data)
        {
            if (entityComponent == null || data == null)
            {
                Log.Warning("ShowJumpChargeBar: invalid argument.");
                return;
            }

            entityComponent.ShowEntity(
                typeof(JumpChargeBarEntity),
                Constant.EntityGroup.UIWorld,
                AssetUtility.GetOtherAsset("JumpChargeBar"),
                Constant.AssetPriority.Other,
                data);
        }

        public static void ShowDirectionalArrow(this EntityComponent entityComponent, DirectionalArrowEntityData data)
        {
            if (entityComponent == null || data == null)
            {
                Log.Warning("ShowDirectionalArrow: invalid argument.");
                return;
            }

            entityComponent.ShowEntity(
                typeof(DirectionalArrowEntity),
                Constant.EntityGroup.UIWorld,
                AssetUtility.GetOtherAsset("DirectionalArrow"),
                Constant.AssetPriority.Other,
                data);
        }

        #endregion

        #region 车手与自行车实体

        public static void ShowCyclist(this EntityComponent entityComponent, CyclistEntityData data)
        {
            entityComponent.ShowEntity(typeof(CyclistEntity), Constant.EntityGroup.Bicycle, AssetUtility.GetCyclistAsset(data.AssetName), Constant.AssetPriority.Bicycle, data);
        }

        public static void showBike(this EntityComponent entityComponent, BikeControllerData data)
        {
            entityComponent.ShowEntity(typeof(BikeController), Constant.EntityGroup.Bicycle, AssetUtility.GetBicycleAsset(data.AssetName), Constant.AssetPriority.Bicycle, data);
        }

        #endregion

        #region 配饰

        public static void ShowAccessory(this EntityComponent entityComponent, AccessoryEntityData data)
        {
            if (data == null)
            {
                return;
            }

            entityComponent.ShowEntity(typeof(AccessoriesEntity), Constant.EntityGroup.Bicycle, AssetUtility.GetAccessoryAsset(data.AssetName), Constant.AssetPriority.Bicycle, data);
        }

        public static void ShowEquippedAccessoriesForCyclist(this EntityComponent entityComponent, CyclistEntity cyclist)
        {
            if (entityComponent == null || cyclist == null)
            {
                return;
            }

            entityComponent.ShowEquippedAccessoriesForOwnerEntity(cyclist.Id, null, null, cyclist.TypeId);
        }

        /// <summary>
        /// 为摔落布偶创建一份饰品：挂接路径按源车手配置计算（骨骼层级与命名一致），Hide 布偶时由实体系统回收。
        /// </summary>
        public static void ShowEquippedAccessoriesForRagdoll(this EntityComponent entityComponent, RagdollEntity ragdoll, CyclistEntity sourceCyclist)
        {
            if (entityComponent == null || ragdoll == null || sourceCyclist == null)
            {
                return;
            }

            entityComponent.ShowEquippedAccessoriesForOwnerEntity(
                ragdoll.Id,
                null,
                null,
                sourceCyclist.TypeId,
                sourceCyclist);
        }

        /// <summary>
        /// 隐藏挂在指定父实体下的饰品实体（子实体中的 <see cref="AccessoriesEntity"/>），用于关内换装刷新等。
        /// </summary>
        public static void HideAttachedAccessoryEntitiesForOwner(this EntityComponent entityComponent, Entity owner)
        {
            if (entityComponent == null || owner == null)
            {
                return;
            }

            UnityGameFramework.Runtime.Entity[] children = entityComponent.GetChildEntities(owner.Id);
            if (children == null)
            {
                return;
            }

            for (int i = 0; i < children.Length; i++)
            {
                UnityGameFramework.Runtime.Entity child = children[i];
                if (child != null && child.Logic is AccessoriesEntity acc)
                {
                    entityComponent.HideEntity(acc);
                }
            }
        }

        /// <summary>
        /// 按当前存档重新挂接饰品：先移除已有饰品实体再 <see cref="ShowEquippedAccessoriesForCyclist"/>，不改变车手状态机。
        /// </summary>
        public static void RefreshEquippedAccessoriesForCyclist(this EntityComponent entityComponent, CyclistEntity cyclist)
        {
            if (entityComponent == null || cyclist == null)
            {
                return;
            }

            entityComponent.HideAttachedAccessoryEntitiesForOwner(cyclist);
            entityComponent.ShowEquippedAccessoriesForCyclist(cyclist);
        }

        public static void ShowEquippedAccessoriesForOwnerEntity(
            this EntityComponent entityComponent,
            int ownerEntityId,
            List<int> spawnedEntityIds = null,
            IList<int> accessoryTableIdsOverride = null,
            int ownerCyclistTableIdOverride = 0,
            CyclistEntity attachPathSourceCyclist = null)
        {
            if (entityComponent == null || ownerEntityId == 0)
            {
                return;
            }

            int ownerCyclistTableId = ownerCyclistTableIdOverride;
            if (ownerCyclistTableId == 0)
            {
                Entity ownerEntity = GameEntry.Entity.GetGameEntity(ownerEntityId);
                ownerCyclistTableId = ownerEntity != null ? ownerEntity.TypeId : 0;
            }

            if (ownerCyclistTableId == 0)
            {
                return;
            }

            IList<int> equippedAccessoryIds = accessoryTableIdsOverride != null
                ? accessoryTableIdsOverride
                : PlayerLoadoutExtension.GetEquippedAccessoryIds(ownerCyclistTableId);

            Entity ownerEntityForAttach = GameEntry.Entity.GetGameEntity(ownerEntityId);
            Transform attachPathRoot = attachPathSourceCyclist?.CachedTransform ?? ownerEntityForAttach?.CachedTransform;
            CyclistPrefabConfig prefabConfig = attachPathSourceCyclist?.CyclistPrefabConfig
                ?? AccessoryConfigUtility.ResolveCyclistPrefabConfig(ownerEntityForAttach);

            for (int i = 0; i < equippedAccessoryIds.Count; i++)
            {
                int accessoryTableId = equippedAccessoryIds[i];
                DRAccessories row = GameEntry.DataTable.GetDataRow<DRAccessories>(accessoryTableId);
                if (row == null)
                {
                    continue;
                }

                if (ownerCyclistTableId != 0 && !AccessoryConfigUtility.IsAccessoryAllowedForCyclist(row, ownerCyclistTableId))
                {
                    continue;
                }

                AccessoryType accessoryType = AccessoryConfigUtility.ParseAccessoryType(row.Type);
                string attachPath = AccessoryConfigUtility.GetAccessoryAttachPath(
                    prefabConfig,
                    attachPathRoot,
                    accessoryType);

                int accessoryEntityId = CommonUtility.PermanentId;
                AccessoryEntityData data = new AccessoryEntityData(accessoryEntityId, accessoryTableId)
                {
                    AssetName = row.AssetName,
                    OwnerEntityId = ownerEntityId,
                    Type = row.Type,
                    AttachType = row.AttachType,
                    AttachPath = attachPath,
                    Position = Vector3.zero,
                    Rotation = Quaternion.identity,
                };

                entityComponent.ShowAccessory(data);
                spawnedEntityIds?.Add(accessoryEntityId);
            }
        }

        #endregion

        #region 布娃娃

        /// <summary>
        /// 显示摔落人偶实体。用于角色身体碰撞后生成物理人偶。
        /// </summary>
        public static void ShowRagdoll(this EntityComponent entityComponent, RagdollEntityData data)
        {
            if (data == null)
                return;

            entityComponent.ShowEntity(typeof(RagdollEntity), Constant.EntityGroup.RagDoll, AssetUtility.GetRagDoolAsset(data.AssetName), Constant.AssetPriority.Bicycle, data);
        }

        #endregion

        #region 商店与展示模型

        public static void ShowShopDisplayModel(this EntityComponent entityComponent, ShopDisplayModelData data)
        {
            entityComponent.ShowEntity(typeof(ShopDisplayModel), Constant.EntityGroup.System, AssetUtility.GetOtherAsset(data.AssetName), Constant.AssetPriority.Other, data);
        }

        public static void ShowMenuDisplayModel(this EntityComponent entityComponent, MenuDisplayModelData data)
        {
            entityComponent.ShowEntity(typeof(MenuDisplayModel), Constant.EntityGroup.System, AssetUtility.GetOtherAsset(data.AssetName), Constant.AssetPriority.Other, data);
        }

        /// <summary>
        /// 展示用角色模型：与关卡相同资源与 Bicycle 实体组，创建后由逻辑附着到商店展示节点。
        /// </summary>
        public static void ShowDisplayModelCyclist(this EntityComponent entityComponent, DisplayModelData data)
        {
            entityComponent.ShowEntity(typeof(DisplayModel), Constant.EntityGroup.Bicycle, AssetUtility.GetCyclistAsset(data.AssetName), Constant.AssetPriority.Bicycle, data);
        }

        /// <summary>
        /// 展示用车辆模型：与关卡相同资源与 Bicycle 实体组，创建后由逻辑附着到商店展示节点。
        /// </summary>
        public static void ShowDisplayModelBike(this EntityComponent entityComponent, DisplayModelData data)
        {
            entityComponent.ShowEntity(typeof(DisplayModel), Constant.EntityGroup.Bicycle, AssetUtility.GetBicycleAsset(data.AssetName), Constant.AssetPriority.Bicycle, data);
        }

        #endregion
    }
}
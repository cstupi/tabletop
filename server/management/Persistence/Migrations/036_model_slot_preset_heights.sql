-- 036_model_slot_preset_heights.sql: an imported slot's height is the rulebook's volumetric line-of-sight preset for its base (ArmyForgeImport.HeightFromBase:
-- 25 mm 1", 32 mm 1.25", 40 mm 1.5", 50 mm 2", 60 mm 3", 100 mm 4" off the base's larger side, linear between, d/25 below 25 mm, 4" above 100 mm).
-- Slots still on the height the import used to write (1.5 x the base's larger side) move to the preset; a height the player set is kept.
update management.model_slot s set height = p.h
  from (select id, greatest(base_a, base_b) * 25.4 as d from management.model_slot) m,
       lateral (select case
         when m.d <= 25 then m.d / 25
         when m.d <= 32 then 1 + 0.25 * (m.d - 25) / 7
         when m.d <= 40 then 1.25 + 0.25 * (m.d - 32) / 8
         when m.d <= 50 then 1.5 + 0.5 * (m.d - 40) / 10
         when m.d <= 60 then 2 + (m.d - 50) / 10
         when m.d < 100 then 3 + (m.d - 60) / 40
         else 4 end as h) p
 where s.id = m.id and abs(s.height - 1.5 * greatest(s.base_a, s.base_b)) < 1e-6;

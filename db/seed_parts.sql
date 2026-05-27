-- =====================================================================
--  QualiTrack — Initial catalog seed (ALT FW + ÜST FW)
--  Run AFTER schema.sql.  Idempotent: re-runs only insert missing parts.
-- =====================================================================

-- ---- Projects -------------------------------------------------------
insert into projects (code, name) values
    ('ALT FW', 'Alt Frontwall'),
    ('ÜST FW', 'Üst Frontwall')
on conflict (code) do nothing;

-- ---- ALT FW parts ---------------------------------------------------
insert into parts (project_id, reference_code)
select p.id, ref.code
from projects p
cross join (values
    ('K-PZ31-V10110-AH'),
    ('K-PZ31-V10110-BJ'),
    ('K-TZ31-V10110-CE'),
    ('K-PZ31-V10111-AK'),
    ('K-PZ31-V10111-BM'),
    ('K-TZ31-V10111-CE'),
    ('K-PZ31-17912-AE'),
    ('K-PZ31-17912-BC'),
    ('K-PZ31-V24372-AL'),
    ('K-PZ31-V24373-AM'),
    ('K-PZ31-V109A26-AF'),
    ('K-PZ31-V109A26-BF'),
    ('K-PZ31-B10746-BD'),
    ('K-PZ31-B10746-KD'),
    ('K-PZ31-B10746-RC'),
    ('K-PZ31-V109A52-AE'),
    ('K-PZ31-V109A53-AC'),
    ('K-PZ31-V10598-AG'),
    ('K-PZ31-B10746-DD'),
    ('K-PZ31-14B114-AA'),
    ('K-SZ31-B10746-SD'),
    ('K-PZ31-B10746-FD'),
    ('K-PZ31-B10746-GE'),
    ('K-PZ31-B60100-HB'),
    ('K-PZ31-V101A58-AB'),
    ('K-PZ31-B60100-JC'),
    ('K-PZ31-V20058-AC'),
    ('K-PZ31-V20059-AC'),
    ('K-PZ31-V10037-AA'),
    ('K-PZ31-B60100-VC'),
    ('K-PZ31-V10036-AA'),
    ('K-SZ31-B10746-TB'),
    ('K-SZ31-B10746-VB'),
    ('K-PZ31-V10746-AD'),
    ('K-PZ31-B10746-HE'),
    ('K-PZ31-B10746-JF'),
    ('K-PZ31-B10746-LC'),
    ('K-PZ31-V107A02-AE'),
    ('K-PZ31-B10746-ED'),
    ('K-PZ31-B10746-MD'),
    ('K-PZ31-V10698-AC'),
    ('K-PZ31-V10698-CB'),
    ('K-PZ31-V10698-EC'),
    ('K-PZ31-V10692-AC'),
    ('K-PZ31-V10710-AC'),
    ('K-PZ31-V10711-AC'),
    ('K-PZ31-V10488-AA'),
    ('K-PZ31-V10491-AB'),
    ('K-PZ31-V112C74-AE'),
    ('K-PZ31-V112C74-BD'),
    ('K-PZ31-V112B78-CC'),
    ('K-PZ31-V112B79-CC'),
    ('K-PZ31-V112B77-AB')
) as ref(code)
where p.code = 'ALT FW'
on conflict (project_id, reference_code) do nothing;

-- ---- ÜST FW parts ---------------------------------------------------
insert into parts (project_id, reference_code)
select p.id, ref.code
from projects p
cross join (values
    ('S741-D10126-BH'),
    ('S741-D10127-BH'),
    ('K-S741-D24373-AC'),
    ('K-S741-D24372-AD'),
    ('S741-109A52-AD'),
    ('S741-109A53-AC'),
    ('K-S741-D20058-AE'),
    ('K-S741-D20059-AE')
) as ref(code)
where p.code = 'ÜST FW'
on conflict (project_id, reference_code) do nothing;

-- ---- Verify ---------------------------------------------------------
select p.code as project, count(pt.id) as part_count
from projects p
left join parts pt on pt.project_id = p.id
group by p.code
order by p.code;

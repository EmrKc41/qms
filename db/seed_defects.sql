-- =====================================================================
--  QualiTrack — Default defect catalog seed
--  Idempotent (on_conflict do nothing).  Run once.
-- =====================================================================

insert into defect_catalog (code, label) values
    ('PUNTA_CATLAK',        'Punta çatlak'),
    ('PUNTADA_CATLAK',      'Puntada çatlak'),
    ('PUNTA_CATLAK_3DEN',   'Punta çatlak, 3''den fazla'),
    ('TUCKER_KAYNAGI',      'Tucker kaynağı'),
    ('TUCKER_KAPALI',       'Tucker kapalı'),
    ('KAYNAKTA_DELIK',      'Kaynakta delik'),
    ('KAYNAKTA_ERIME',      'Kaynakta erime'),
    ('KAYNAK_HATASI',       'Kaynak hatası'),
    ('KESIM_HATASI',        'Kesim hatası'),
    ('KESIM_2_PARCA',       'Kesim hatası, 2 parça'),
    ('YIRTIK',              'Yırtık'),
    ('RW_EKSIK_PUNTA',      'RW tutmayan eksik punta'),
    ('EZIK',                'Ezik'),
    ('PASLI',               'Paslı'),
    ('CIZIK',               'Çizik'),
    ('YANLIS_DELIK',        'Yanlış delik'),
    ('DELIK_HATALI',        'Delik hatalı / kaymış'),
    ('OLCU_HATASI',         'Ölçü hatası'),
    ('YANLIS_PARCA',        'Yanlış parça'),
    ('DOLGU_EKSIK',         'Dolgu eksik')
on conflict (code) do nothing;

select count(*) as defect_count from defect_catalog;

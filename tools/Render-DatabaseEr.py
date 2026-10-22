"""Fiziksel şema metadata'sından çevrimdışı ER görselleri ve HTML inceleme sayfası."""
from pathlib import Path
from html import escape
import json

ROOT = Path(__file__).resolve().parent.parent / 'docs' / 'veritabani-tasarimi'
DATA = json.loads((ROOT / 'sema-metadata.json').read_text(encoding='utf-8-sig'))
TABLES = {table['name']: table for table in DATA['tables']}
LABELS = {
    'Staff': 'Personel kullanıcıları', 'Students': 'Öğrenci giriş hesapları',
    'StudentAccountLink': 'Hesap / profil bağlantısı', 'LegacyMember': 'Arşiv üye kimliği',
    'ProgramProgramDepartment': 'Bölümler', 'ProgramProgramStudent': 'Öğrenci profilleri',
    'ProgramParticipation': 'Katılım dönemleri', 'ProgramAdvisorAssignment': 'Danışman atama geçmişi',
    'ProgramMonthlyPlan': 'Aylık çalışma planları', 'ProgramPlannedDay': 'Planlanan günler',
    'ProgramPlanExcludedDay': 'Sınav / dışlanan günler', 'ProgramProgramWorkUnit': 'Çalışma birimleri',
    'ProgramProgramLeave': 'İzin talepleri', 'ProgramProgramTask': 'Görevler',
    'ProgramTaskEvaluation': 'Görev değerlendirmeleri', 'ProgramProgramAttendance': 'Devam kayıtları',
    'ProgramQrWindow': 'QR oturumları', 'ProgramProgramNotice': 'Devamsızlık bildirimleri',
    'ProgramProgramAudit': 'İşlem izleri', 'ProgramProgramPolicy': 'Program parametreleri',
    'ProgramProgramHoliday': 'Tatil takvimi', 'ProgramIntegrityHistory': 'Şema sürüm günlüğü'
}

def render_svg(filename, title, positions, height, preferred=None):
    width = max(x for x, y in positions.values()) + 320
    node_width, node_height = 280, 210
    parts = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}" role="img" aria-labelledby="title desc">',
             f'<title id="title">{escape(title)}</title><desc id="desc">SQL Server fiziksel şemasındaki tablolar, birincil ve yabancı anahtarlar. Tam alanlar veri sözlüğündedir.</desc>',
             '<defs><marker id="many" markerWidth="18" markerHeight="18" refX="15" refY="9" orient="auto"><path d="M2 9L15 2M2 9L15 9M2 9L15 16" fill="none" stroke="#8292aa" stroke-width="1.5"/></marker><marker id="one" markerWidth="18" markerHeight="18" refX="15" refY="9" orient="auto"><path d="M10 2V16M15 2V16" stroke="#8292aa" stroke-width="1.5"/></marker></defs>',
             '<style>text{font-family:Segoe UI,Arial,sans-serif}.edge{fill:none;stroke:#8292aa;stroke-width:1.6}.edge-label{font-size:11px;fill:#4e637f;paint-order:stroke;stroke:#f5f7fb;stroke-width:5px;stroke-linejoin:round}.label{font-size:14px;fill:#fff;font-weight:700}.physical{font-size:10px;fill:#cad6e9}.field{font-size:12px;fill:#273e60}.key{font-size:9px;fill:#8a6900;font-weight:700}.type{font-size:10px;fill:#708098}.note{font-size:12px;fill:#61728d}</style>',
             f'<rect width="{width}" height="{height}" fill="#f5f7fb"/>',
             f'<text x="40" y="40" fill="#0e1d3f" font-size="23" font-weight="700">{escape(title)}</text>',
             '<text class="note" x="40" y="66">PK: birincil anahtar · FK: fiziksel yabancı anahtar · çatallı uç: çok kayıt · çift çizgi: tek kayıt</text>']
    edges = [edge for edge in DATA['relations'] if edge['parent'] in positions and edge['child'] in positions]
    for n, edge in enumerate(edges):
        px, py = positions[edge['parent']]
        cx, cy = positions[edge['child']]
        if py == cy:
            direction = 1 if cx > px else -1
            start = (px + (node_width if direction == 1 else 0), py + 110)
            end = (cx + (0 if direction == 1 else node_width), cy + 110)
            mid = (start[0] + end[0]) / 2
            path = f'M{start[0]} {start[1]}H{end[0]}'
            label = (mid, start[1] - 8)
        elif px == cx:
            direction = 1 if cy > py else -1
            start = (px + node_width / 2, py + (node_height if direction == 1 else 0))
            end = (cx + node_width / 2, cy + (0 if direction == 1 else node_height))
            path = f'M{start[0]} {start[1]}V{end[1]}'
            label = (start[0] + 47, (start[1] + end[1]) / 2)
        else:
            down = cy > py
            start = (px + node_width / 2, py + (node_height if down else 0))
            end = (cx + node_width / 2, cy + (0 if down else node_height))
            mid_y = (start[1] + end[1]) / 2 + (n % 4 - 1) * 16
            path = f'M{start[0]} {start[1]}V{mid_y}H{end[0]}V{end[1]}'
            label = ((start[0] + end[0]) / 2, mid_y - 7)
        marker = 'one' if edge['unique'] else 'many'
        parts.append(f'<path class="edge" d="{path}" marker-end="url(#{marker})"/>')
        relation_label = f'R{n+1:02}'
        parts.append(f'<text class="edge-label" x="{label[0]}" y="{label[1]}" text-anchor="middle">{escape(relation_label)}</text>')
    for name, (x, y) in positions.items():
        fields = TABLES[name]['columns']
        selection = preferred.get(name, []) if preferred else []
        if selection:
            fields = [next(field for field in fields if field['name'] == column) for column in selection]
        else:
            fields = [field for field in fields if field['pk'] or field['fk'] or field['name'] in ['Name','StudentNo','Year','Month','Start','End','Role','Date','From','Until']][:7]
        parts.extend([f'<rect x="{x}" y="{y}" width="{node_width}" height="{node_height}" rx="10" fill="#fff" stroke="#d9e1ed"/>',
                      f'<path d="M{x+10} {y}H{x+node_width-10}Q{x+node_width} {y} {x+node_width} {y+10}V{y+57}H{x}V{y+10}Q{x} {y} {x+10} {y}" fill="#0e1d3f"/>',
                      f'<text class="label" x="{x+14}" y="{y+24}">{escape(LABELS.get(name,name))}</text>',
                      f'<text class="physical" x="{x+14}" y="{y+43}">{name}</text>'])
        for index, field in enumerate(fields):
            fy = y + 79 + index * 17
            keys = ('PK ' if field['pk'] else '') + ('FK' if field['fk'] else '')
            parts.append(f'<text class="key" x="{x+12}" y="{fy}">{keys}</text>')
            parts.append(f'<text class="field" x="{x+52}" y="{fy}">{escape(field["name"])}</text>')
            short_type = field['type'].replace('uniqueidentifier','GUID')
            parts.append(f'<text class="type" x="{x+node_width-12}" y="{fy}" text-anchor="end">{escape(short_type)}</text>')
        parts.append(f'<text class="note" x="{x+14}" y="{y+node_height-13}" font-size="10">{len(TABLES[name]["columns"])} alan · tam liste veri sözlüğünde</text>')
    parts.append('<text class="note" x="40" y="1055" font-weight="700">Fiziksel ilişki anahtarı</text>')
    for index, edge in enumerate(edges):
        lx = 40 if index % 2 == 0 else 40 + width / 2
        ly = 1080 + (index // 2) * 21
        description = f'R{index+1:02}  {edge["parent"]}.Id → {edge["child"]}.{edge["column"]}'
        parts.append(f'<text class="note" x="{lx}" y="{ly}" style="font-size:10px">{escape(description)}</text>')
    parts.append(f'<text class="note" x="40" y="{height-28}">21 Ekim 2026 · Fiziksel SQL Server metadata kaynağı · Bu görünüm: {len(positions)} tablo / {len(edges)} FK · Tam ER kaynağı: er-diyagrami.mmd</text></svg>')
    (ROOT / filename).write_text('\n'.join(parts), encoding='utf-8')

core = {
    'Staff':(40,110),'ProgramProgramStudent':(400,110),'ProgramProgramDepartment':(760,110),'Students':(1120,110),
    'ProgramAdvisorAssignment':(40,450),'ProgramParticipation':(400,450),'ProgramMonthlyPlan':(760,450),'StudentAccountLink':(1120,450),
    'ProgramProgramWorkUnit':(40,790),'ProgramPlanExcludedDay':(400,790),'ProgramPlannedDay':(760,790),'LegacyMember':(1120,790)
}
render_svg('er-temel.svg','Vize kapsamı · Öğrenci, kullanıcı, danışman ve aylık plan',core,1300,{
    'ProgramMonthlyPlan':['Id','ParticipationId','Year','Month','ApprovedBy'],
    'ProgramParticipation':['Id','StudentId','Start','End','AdvisorId','UnitId'],
    'Staff':['Id','Username','Role','Faculty','Department','IsActive'],
    'Students':['Id','StudentNo','StudentEmail'],
    'ProgramProgramStudent':['Id','StudentNo','Name','DepartmentId','RegistrationYear','Active'],
    'ProgramProgramDepartment':['Id','Faculty','Name','Active'],
    'ProgramProgramWorkUnit':['Id','Faculty','Name','Active'],
    'ProgramPlannedDay':['Id','PlanId','Date','Slot','Hours','HasClass'],
    'LegacyMember':['Id','StudentNo']})
extension = {
    'ProgramParticipation':(40,110),'Staff':(400,110),'ProgramQrWindow':(760,110),
    'ProgramProgramLeave':(40,450),'ProgramProgramTask':(400,450),'ProgramProgramAttendance':(760,450),
    'ProgramProgramNotice':(40,790),'ProgramTaskEvaluation':(400,790),'ProgramPlannedDay':(760,790)
}
render_svg('er-sonraki-moduller.svg','Modül genişlemesi · İzin, devam, görev ve bildirim',extension,1300)

sections = []
for table in DATA['tables']:
    rows = ''.join(f'<tr><td>{escape(c["name"])}</td><td>{escape(c["type"])}</td><td>{"PK " if c["pk"] else ""}{"FK" if c["fk"] else ""}</td><td>{"Evet" if c["nullable"] else "Hayır"}</td></tr>' for c in table['columns'])
    sections.append(f'<details><summary>{escape(LABELS.get(table["name"],table["name"]))} <small>{table["name"]} · {len(table["columns"])} alan</small></summary><div class="scroll"><table><thead><tr><th>Alan</th><th>SQL türü</th><th>Anahtar</th><th>NULL</th></tr></thead><tbody>{rows}</tbody></table></div></details>')
html = '''<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>İŞKUR · Veritabanı tasarımı</title>
<style>:root{font-family:Segoe UI,Arial,sans-serif;color:#0e1d3f;background:#f4f6fa;line-height:1.6}*{box-sizing:border-box}body{margin:0}header{padding:34px max(24px,calc((100vw - 1200px)/2));background:#0e1d3f;color:white;border-bottom:4px solid #ffc90d}header small{color:#ffc90d;letter-spacing:.12em}h1{font-size:2rem;margin:12px 0}header p{color:#c7d2e5;max-width:800px;margin-bottom:0}main{max-width:1250px;margin:auto;padding:32px 24px 60px}h2{font-size:1.25rem;margin:0 0 15px}section{background:white;border:1px solid #dbe3ee;border-radius:12px;padding:24px;margin:0 0 24px}a{color:inherit;text-underline-offset:4px}nav{display:flex;gap:12px;flex-wrap:wrap;margin:0 0 25px}nav a{background:white;border:1px solid #dbe3ee;border-radius:7px;padding:10px 15px;font-size:.8rem;text-decoration:none;min-height:44px}.scroll{overflow:auto;border:1px solid #dbe3ee;border-radius:7px}.diagram{width:100%;min-width:900px;display:block}.note{background:#f0f4fa;border-left:3px solid #aebed6;padding:14px 18px;font-size:.85rem}.grid{display:grid;grid-template-columns:1fr 1fr;gap:20px}.metric{padding:18px;background:#f5f7fb;border-radius:9px}.metric strong{display:block;font-size:1.8rem}.metric span{font-size:.8rem;color:#61728c}table{border-collapse:collapse;width:100%;min-width:580px;font-size:.82rem;text-align:left}th,td{padding:12px 15px;border-bottom:1px solid #e5eaf2}th{background:#f7f9fc;font-size:.72rem}details{border:1px solid #dbe3ee;border-radius:8px;margin:10px 0;padding:15px}summary{cursor:pointer;font-size:.9rem;font-weight:600;min-height:30px}summary small{display:block;margin-left:16px;font-size:.72rem;color:#61728c;font-weight:400}details .scroll{margin-top:15px}code{font-size:.8rem;background:#f0f3f8;padding:2px 5px}footer{text-align:center;padding:20px;color:#61728c;font-size:.75rem}a:focus-visible,summary:focus-visible{outline:3px solid #ad8100;outline-offset:3px}@media(max-width:650px){main{padding:20px 14px}section{padding:18px}.grid{grid-template-columns:1fr}header{padding:26px 20px}h1{font-size:1.6rem}}@media print{header{background:white;color:#0e1d3f}header p{color:#61728c}nav{display:none}.diagram{min-width:0}.scroll{overflow:visible}section{break-inside:avoid}main{padding:0}}</style>
<header><small>SELÇUK ÜNİVERSİTESİ / İŞKUR GENÇLİK PROGRAMI</small><h1>Veritabanı tasarımı</h1><p>Öğrenci kimliğinden aylık çalışma planına uzanan ilişkisel yapı. Yıllar ve katılım dönemleri ayrılır; geçmiş atamalar ve gerçekleşen kayıtlar korunur.</p></header><main>
<nav aria-label="Belge bölümleri"><a href="#core">Temel ER diyagramı</a><a href="#modules">Sonraki modüller</a><a href="#history">Ay / yıl ayrımı</a><a href="#dictionary">Veri sözlüğü</a><a href="README.md">Tasarım belgesi ↗</a><a href="er-diyagrami.mmd">Tam ER kaynağı ↗</a></nav>
<section><div class="grid"><div class="metric"><strong>22 tablo · 25 FK</strong><span>Bu teslimde belgelenen program, kullanıcı ve kimlik bağlantı yapısı</span></div><div class="metric"><strong>3 yıl · 4 ay · 2 katılım</strong><span>Aynı kurgusal öğrenciye ait, ayrı test veritabanındaki örnekler</span></div></div><p class="note">Kişi ve işlem örnekleri yalnız IskurVerification_DatabaseDesign_20261021 veritabanındadır. Gerçek öğrenci kayıtlarına örnek veri eklenmedi. Sekreterlik ve dekanlık mevcut ortak FACULTY rolüyle temsil edilir.</p></section>
<section id="core"><h2>01 · Vizeye kadar gerekli temel yapı</h2><p>Öğrenci hesabı, kalıcı öğrenci profili ve programa katılım birbirinden ayrılır. Her aylık plan bir katılım dönemine bağlanır.</p><div class="scroll" tabindex="0" aria-label="Temel ER diyagramı; yatay kaydırılabilir"><img class="diagram" src="er-temel.svg" alt="Öğrenci, bölüm, kullanıcı, katılım, danışman ataması ve aylık plan tablolarının anahtar ilişkileri"></div><p><a href="er-temel.svg">Diyagramı tam boy aç ↗</a></p></section>
<section id="modules"><h2>02 · İzin, devam ve görev modüllerinin veri yapısı</h2><p>Bu tablolar mevcut fiziksel şemada hazırdır. Ayrıntılı işlev geliştirmesi sonraki aşamada sürdürülebilir. İlişki okları, şemadaki gerçek FK metadata'sından üretilmiştir.</p><div class="scroll" tabindex="0" aria-label="Modül ER diyagramı; yatay kaydırılabilir"><img class="diagram" src="er-sonraki-moduller.svg" alt="Katılım ve personele bağlanan izin, devam, QR, görev, değerlendirme ve bildirim ilişkileri"></div><p class="note">Bu iki görsel odaklanmış alt görünümlerdir. Denetim günlüğü, parametre ve tatil gibi bağımsız tablolar dahil tüm alanlar aşağıda, bütün fiziksel ilişkiler tam Mermaid kaynağında bulunur.</p></section>
<section id="history"><h2>03 · Aynı öğrenci, farklı aylar ve yıllar</h2><div class="scroll"><table><thead><tr><th>Öğrenci no</th><th>Katılım</th><th>Yıl</th><th>Ay</th><th>Planlanan saat</th></tr></thead><tbody><tr><td>990000101</td><td>2025–2026</td><td>2025</td><td>10</td><td>11,25</td></tr><tr><td>990000101</td><td>2025–2026</td><td>2025</td><td>11</td><td>11,25</td></tr><tr><td>990000101</td><td>2026–2027</td><td>2026</td><td>10</td><td>11,25</td></tr><tr><td>990000101</td><td>2026–2027</td><td>2027</td><td>1</td><td>11,25</td></tr></tbody></table></div><p class="note">Benzersiz anahtar: <code>ParticipationId + Year + Month</code>. Ekim 2025 ve Ekim 2026 farklı kayıtlardır. Aynı öğrenci yeni katılım döneminde de önceki kayıtlarını korur. Örnek günler veri yapısını gösterir; bütün haftaları kapsayan iş kuralı kabul planı değildir.</p></section>
<section id="dictionary"><h2>04 · Alanlar, birincil ve yabancı anahtarlar</h2><p>SQL Server metadata'sından üretildi. Ayrıntılı indeks, CHECK ve silme davranışları <a href="veri-sozlugu.md">tam veri sözlüğünde</a> yer alır.</p>''' + ''.join(sections) + '''</section></main><footer>21 Ekim 2026 · Gereksinim analizi / Veritabanı tasarımı · Çevrimdışı incelemeye uygundur.</footer></html>'''
(ROOT / 'index.html').write_text(html,encoding='utf-8')
print('İki SVG ER görünümü ve çevrimdışı HTML veri sözlüğü üretildi.')



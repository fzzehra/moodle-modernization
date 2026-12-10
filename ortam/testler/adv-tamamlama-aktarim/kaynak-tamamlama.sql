-- Kaynak (izole Moodle kopyası, advtam): tamamlama kayıtlarının bağımsız sayımı ve listesi. Salt okunur.
select 'm_course_completions_toplam' as olcu, count(*)::text as deger from m_course_completions
union all select 'timecompleted_dolu', count(*)::text from m_course_completions where coalesce(timecompleted,0) > 0
union all select 'timecompleted_bos', count(*)::text from m_course_completions where coalesce(timecompleted,0) = 0
union all select 'olcut_tamamlama_toplam', count(*)::text from m_course_completion_crit_compl
union all select 'icerik_md5', md5(coalesce(string_agg(id||':'||userid||':'||course||':'||coalesce(timecompleted,0), '|' order by id), '')) from m_course_completions;
select cc.id, cc.userid, u.username, cc.course, c.shortname, cc.timecompleted,
       to_char(to_timestamp(cc.timecompleted) at time zone 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS"Z"') as tamamlandi_utc
from m_course_completions cc join m_user u on u.id = cc.userid join m_course c on c.id = cc.course
order by cc.id;
select k.id, k.userid, k.course, cr.criteriatype, cr.role, k.timecompleted
from m_course_completion_crit_compl k join m_course_completion_criteria cr on cr.id = k.criteriaid order by k.id;

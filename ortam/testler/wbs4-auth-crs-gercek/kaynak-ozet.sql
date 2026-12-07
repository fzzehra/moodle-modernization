select 'user',count(*),md5(string_agg(t::text,'|' order by id)) from m_user t
union all select 'course',count(*),md5(string_agg(t::text,'|' order by id)) from m_course t
union all select 'course_categories',count(*),md5(string_agg(t::text,'|' order by id)) from m_course_categories t
union all select 'course_sections',count(*),md5(string_agg(t::text,'|' order by id)) from m_course_sections t
union all select 'user_enrolments',count(*),md5(string_agg(t::text,'|' order by id)) from m_user_enrolments t
union all select 'enrol',count(*),md5(string_agg(t::text,'|' order by id)) from m_enrol t
union all select 'role_assignments',count(*),md5(string_agg(t::text,'|' order by id)) from m_role_assignments t;

import unittest
from unittest.mock import patch
from karsilastirma import Gozlem,AYNI,DUZELDI,FARK,BEKLIYOR
from senaryolar.t_file import decision,multipart,scenario,legacy,sql

def obs(checks,**detail):return [Gozlem('T-FILE-10','yeni','okuma','synthetic','test',sonra={'checks':checks,**detail})]
class FileComparisonContractTests(unittest.TestCase):
 def test_draft_fix_requires_both_controls_and_actual_moodle_draft_cleanup(self):
  def draft(active,stale=True,task='file_trash_cleanup_task'):
   return obs({'active_old_draft_preserved':active,'young_preserved':True,'stale_removed':stale},
              state={'active':'preserved' if active else 'removed','young':'preserved','stale':'removed' if stale else 'preserved'},
              task=task,maintenance_http=202)
  self.assertEqual(BEKLIYOR,decision(8,draft(True,False,'file_temp_cleanup_task'),draft(True))[0])
  self.assertEqual(BEKLIYOR,decision(8,draft(False,False),draft(True))[0])
  self.assertEqual(AYNI,decision(8,draft(True),draft(True))[0])
  self.assertEqual(FARK,decision(8,draft(False),draft(False))[0])
  self.assertEqual(DUZELDI,decision(8,draft(False),draft(True))[0])
 def test_quota_bug_requires_new_checks_to_pass(self):
  self.assertEqual(DUZELDI,decision(10,obs({'quota':False}),obs({'quota':True}))[0])
  self.assertEqual(FARK,decision(10,obs({'quota':False}),obs({'quota':False}))[0])
 def test_missing_checks_are_not_passes(self):
  self.assertEqual(BEKLIYOR,decision(1,obs({}),obs({}))[0])
 def test_draft_lifecycle_difference_is_visible(self):
  self.assertEqual(FARK,decision(2,obs({'saved':True},draft_retained=True),obs({'saved':True},draft_retained=False))[0])
 def test_filename_sanitization_difference_is_visible(self):
  self.assertEqual(FARK,decision(12,obs({'safe':True},names=[{'ok':True}]),obs({'safe':True},names=[{'ok':False}]))[0])
 def test_fixture_writes_refuse_shared_containers(self):
  with patch('senaryolar.t_file.MOODLE_WEB_CONTAINER','moodle-docker-webserver-1'):
   with self.assertRaises(AssertionError):legacy('prepare')
  with patch('senaryolar.t_file.MODERN_DB_CONTAINER','docker-modern-db-1'):
   with self.assertRaises(AssertionError):sql('SELECT 1')
 def test_transport_rejects_filename_header_injection(self):
  with self.assertRaises(AssertionError):multipart({},'x\r\nInjected: true',b'x')
 def test_all_original_identifiers_are_registered(self):
  self.assertEqual([f'T-FILE-{n:02d}' for n in range(1,17)],[scenario(n).kimlik for n in range(1,17)])

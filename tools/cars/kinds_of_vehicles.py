"""tools/vehicles/kinds.py under another name, because this folder has a kinds.py of its own."""
import importlib.util, os
_s = importlib.util.spec_from_file_location("vehicles_kinds", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "vehicles", "kinds.py")); _m = importlib.util.module_from_spec(_s); _s.loader.exec_module(_m)
Body = _m.Body

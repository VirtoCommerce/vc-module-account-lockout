import path from "node:path";
import { getDynamicModuleConfiguration } from "@vc-shell/mf-module";

const base = "/modules/$(VirtoCommerce.AccountLockout)/plugins/admin-shell/";
process.env.APP_BASE_PATH = base;

export default getDynamicModuleConfiguration({
  appId: "admin-shell",
  moduleRoot: path.resolve(__dirname, ".."),
  entry: "./src/modules/index.ts",
  remoteName: "account_lockout_admin",
  base,
});

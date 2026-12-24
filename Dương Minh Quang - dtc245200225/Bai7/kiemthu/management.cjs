const { chromium } = require('playwright');
const [name,fragment,expect,file] = process.argv.slice(2);
(async () => {
  const browser = await chromium.launch({channel:'msedge',headless:true,
    proxy:{server:'http://127.0.0.1:1',bypass:'127.0.0.1,localhost'},
    args:['--disable-background-networking','--disable-sync','--disable-component-update','--disable-breakpad','--disable-extensions']});
  try {
    const page = await browser.newPage({viewport:{width:1450,height:980}});
    const url = 'http://127.0.0.1:15672/';
    await page.route('**/*', route=>route.request().url().startsWith(url)?route.continue():route.abort());
    page.setDefaultTimeout(5500);
    await page.goto(url);
    await page.locator('input[name=username]').fill('guest');
    await page.locator('input[name=password]').fill('guest');
    await page.locator('input[name=password]').press('Enter');
    await page.getByText('Overview',{exact:true}).first().waitFor();
    await page.goto(url+'#/'+fragment);
    await page.waitForTimeout(1100);
    if(name==='B3' && !await page.getByText(expect).first().isVisible())
        await page.getByText('Bindings',{exact:true}).first().click();
    await page.getByText(expect).first().waitFor();
    await page.waitForTimeout(500);
    await page.screenshot({path:file,fullPage:true});
  } finally { await browser.close(); }
})().catch(e=>{console.error(e.message);process.exitCode=1;});

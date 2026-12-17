import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { renderMarkdown } from './shared/markdown';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])]
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should render the Aegis navigation', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('.brand h2')?.textContent).toContain('AEGIS');
    const items = Array.from(compiled.querySelectorAll('.nav-item')).map(e => e.textContent ?? '');
    expect(items.some(t => t.includes('Live Monitoring'))).toBe(true);
    expect(items.some(t => t.includes('Root Cause Analysis'))).toBe(true);
  });
});

describe('renderMarkdown', () => {
  it('escapes HTML and renders headings and lists', () => {
    const html = renderMarkdown('## 1. Summary\n- **bold** <script>x</script>\n1. step');
    expect(html).toContain('<h4>1. Summary</h4>');
    expect(html).toContain('<strong>bold</strong>');
    expect(html).toContain('&lt;script&gt;');
    expect(html).not.toContain('<script>');
    expect(html).toContain('<ol><li>step</li></ol>');
  });
});

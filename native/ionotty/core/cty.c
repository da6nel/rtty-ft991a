/* cty.c — see cty.h. GPL-3.0-or-later.
 *
 * The CT format: per entity a header line
 *   Name: CQ: ITU: Cont: Lat: Lon: TZ: Prefix:
 * then its prefixes, comma separated over one or more lines and ended by
 * ';'. "=CALL" is one call, not a prefix; (n) overrides the CQ zone, [n] the
 * ITU zone; <lat/lon>, {cont} and ~tz~ overrides are skipped here. */
#include "cty.h"

#include <ctype.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define PMAX 16

typedef struct { char name[40], prefix[8], cont[4]; int cq, itu; } Ent;
typedef struct { char p[PMAX]; unsigned char exact, cq, itu; short ent; } Pfx;

struct Cty {
  Ent *ent;  int nent;
  Pfx *pfx;  int npfx;     /* sorted by (exact, p) */
  int  nprefix;            /* entries with exact == 0 come first */
};

static int cmp_pfx(const void *a, const void *b) {
  const Pfx *x = a, *y = b;
  if (x->exact != y->exact) return x->exact - y->exact;
  return strcmp(x->p, y->p);
}

static void trim(char *s) {
  char *e = s + strlen(s);
  while (e > s && isspace((unsigned char)e[-1])) *--e = 0;
  char *b = s;
  while (isspace((unsigned char)*b)) b++;
  if (b != s) memmove(s, b, strlen(b) + 1);
}

Cty *cty_parse(const char *text) {
  Cty *c = calloc(1, sizeof *c);
  if (!c) return NULL;
  int ecap = 512, pcap = 32768;
  c->ent = malloc(sizeof *c->ent * ecap);
  c->pfx = malloc(sizeof *c->pfx * pcap);
  if (!c->ent || !c->pfx) { cty_free(c); return NULL; }
  const char *s = text;
  while (*s) {
    /* header line */
    while (*s == '\r' || *s == '\n' || *s == ' ' || *s == '\t') s++;
    if (!*s) break;
    if (*s == '#') { while (*s && *s != '\n') s++; continue; }
    const char *eol = s;
    while (*eol && *eol != '\n') eol++;
    char line[256];
    size_t ll = (size_t)(eol - s) < sizeof line - 1 ? (size_t)(eol - s) : sizeof line - 1;
    memcpy(line, s, ll);
    line[ll] = 0;
    s = eol;
    char *f[9];
    int nf = 0;
    for (char *p = line; nf < 9;) {
      char *q = strchr(p, ':');
      if (!q) break;
      *q = 0;
      f[nf++] = p;
      p = q + 1;
    }
    if (nf < 8) continue;              /* not a header: skip the line */
    if (c->nent == ecap) {
      Ent *ne = realloc(c->ent, sizeof *ne * (ecap *= 2));
      if (!ne) break;
      c->ent = ne;
    }
    Ent *e = &c->ent[c->nent];
    for (int i = 0; i < 8; i++) trim(f[i]);
    snprintf(e->name, sizeof e->name, "%.39s", f[0]);
    e->cq = atoi(f[1]);
    e->itu = atoi(f[2]);
    snprintf(e->cont, sizeof e->cont, "%.3s", f[3]);
    snprintf(e->prefix, sizeof e->prefix, "%.7s", f[7]);
    const int ei = c->nent++;
    /* prefix block up to ';' */
    while (*s && *s != ';') {
      while (*s && (*s == ',' || isspace((unsigned char)*s))) s++;
      if (!*s || *s == ';') break;
      Pfx p;
      memset(&p, 0, sizeof p);
      p.ent = (short)ei;
      p.cq = (unsigned char)e->cq;
      p.itu = (unsigned char)e->itu;
      if (*s == '=') { p.exact = 1; s++; }
      int n = 0;
      while (*s && (isalnum((unsigned char)*s) || *s == '/')) {
        if (n < PMAX - 1) p.p[n++] = (char)toupper((unsigned char)*s);
        s++;
      }
      p.p[n] = 0;
      /* overrides */
      while (*s && *s != ',' && *s != ';' && !isspace((unsigned char)*s)) {
        const char open = *s, close = open == '(' ? ')' : open == '[' ? ']' : open == '<' ? '>'
                                       : open == '{' ? '}' : open == '~' ? '~' : 0;
        if (!close) { s++; continue; }
        const char *v = ++s;
        while (*s && *s != close) s++;
        if (open == '(') p.cq = (unsigned char)atoi(v);
        else if (open == '[') p.itu = (unsigned char)atoi(v);
        if (*s) s++;
      }
      if (!n || (p.exact && !strcmp(p.p, "VERSION"))) continue;
      if (c->npfx == pcap) {
        Pfx *np = realloc(c->pfx, sizeof *np * (pcap *= 2));
        if (!np) break;
        c->pfx = np;
      }
      c->pfx[c->npfx++] = p;
    }
    if (*s == ';') s++;
  }
  if (!c->nent || !c->npfx) { cty_free(c); return NULL; }
  qsort(c->pfx, c->npfx, sizeof *c->pfx, cmp_pfx);
  c->nprefix = 0;
  while (c->nprefix < c->npfx && !c->pfx[c->nprefix].exact) c->nprefix++;
  return c;
}

Cty *cty_load(const char *path) {
  FILE *f = fopen(path, "rb");
  if (!f) return NULL;
  fseek(f, 0, SEEK_END);
  const long n = ftell(f);
  fseek(f, 0, SEEK_SET);
  if (n <= 0 || n > 16 * 1024 * 1024) { fclose(f); return NULL; }
  char *t = malloc((size_t)n + 1);
  if (!t) { fclose(f); return NULL; }
  const size_t got = fread(t, 1, (size_t)n, f);
  fclose(f);
  t[got] = 0;
  Cty *c = cty_parse(t);
  free(t);
  return c;
}

int cty_entities(const Cty *c) { return c ? c->nent : 0; }

void cty_free(Cty *c) {
  if (!c) return;
  free(c->ent);
  free(c->pfx);
  free(c);
}

static const Pfx *find(const Pfx *v, int lo, int hi, const char *key) {
  hi--;
  while (lo <= hi) {
    const int m = (lo + hi) / 2;
    const int r = strcmp(v[m].p, key);
    if (!r) return &v[m];
    if (r < 0) lo = m + 1; else hi = m - 1;
  }
  return NULL;
}

static const Pfx *longest(const Cty *c, const char *s) {
  char k[PMAX];
  int n = (int)strlen(s);
  if (n > PMAX - 1) n = PMAX - 1;
  for (; n > 0; n--) {
    memcpy(k, s, (size_t)n);
    k[n] = 0;
    const Pfx *p = find(c->pfx, 0, c->nprefix, k);
    if (p) return p;
  }
  return NULL;
}

/* parts after '/' that say nothing about the entity */
static int ignorable(const char *p) {
  static const char *const v[] = { "P", "M", "MM", "AM", "QRP", "QRPP", "A", "B", "LH", "R", "J", NULL };
  for (int i = 0; v[i]; i++) if (!strcmp(p, v[i])) return 1;
  return 0;
}

/* the call to judge the shape of (the longest part) and the text to look
 * the prefix up with */
static int split_call(const char *call, char *base, char *look) {
  char buf[PMAX * 2], *part[4];
  int np = 0;
  snprintf(buf, sizeof buf, "%s", call);
  for (char *p = buf; np < 4;) {
    part[np++] = p;
    char *q = strchr(p, '/');
    if (!q) break;
    *q = 0;
    p = q + 1;
  }
  char *keep[4];
  int nk = 0;
  for (int i = 0; i < np; i++) if (part[i][0] && !ignorable(part[i])) keep[nk++] = part[i];
  if (!nk) return 0;
  int bi = 0;
  for (int i = 1; i < nk; i++) if (strlen(keep[i]) > strlen(keep[bi])) bi = i;
  snprintf(base, PMAX, "%s", keep[bi]);
  snprintf(look, PMAX, "%s", base);
  if (nk >= 2) {
    const char *o = keep[bi == 0 ? 1 : 0];
    if (strlen(o) == 1 && isdigit((unsigned char)o[0])) {
      /* W1AW/4: the call area changes */
      char *d = NULL;
      for (char *p = look; *p; p++) if (isdigit((unsigned char)*p)) d = p;
      if (d) *d = o[0];
    } else {
      snprintf(look, PMAX, "%s", o);    /* OK/DL1ABC: OK */
    }
  }
  return 1;
}

int cty_lookup(const Cty *c, const char *call, CtyInfo *out) {
  if (!c || !call || !*call) return 0;
  char up[PMAX * 2];
  int n = 0;
  for (; call[n] && n < (int)sizeof up - 1; n++) up[n] = (char)toupper((unsigned char)call[n]);
  up[n] = 0;
  const Pfx *p = find(c->pfx, c->nprefix, c->npfx, up);
  if (!p) {
    char base[PMAX], look[PMAX];
    if (!split_call(up, base, look)) return 0;
    if (!(p = find(c->pfx, c->nprefix, c->npfx, base))) p = longest(c, look);
  }
  if (!p) return 0;
  if (out) {
    const Ent *e = &c->ent[p->ent];
    out->name = e->name;
    out->prefix = e->prefix;
    out->cont = e->cont;
    out->cq = p->cq;
    out->itu = p->itu;
  }
  return 1;
}

/* prefix, a digit, then 1–4 letters at the end: K5VFY, 4U1ITU, OL100X */
static int shaped(const char *s) {
  const int n = (int)strlen(s);
  if (n < 3 || n > 10) return 0;
  int last = -1;
  for (int i = 0; i < n; i++) {
    if (!isupper((unsigned char)s[i]) && !isdigit((unsigned char)s[i])) return 0;
    if (isdigit((unsigned char)s[i])) last = i;
  }
  if (last < 1 || n - 1 - last < 1 || n - 1 - last > 4) return 0;
  /* the first digit within the first four characters */
  int first = -1;
  for (int i = 0; i < n; i++) if (isdigit((unsigned char)s[i])) { first = i; break; }
  if (first > 3) return 0;
  if (first == 0) {               /* 4U1ITU, 3DA0RS: a letter must follow */
    if (!isupper((unsigned char)s[1])) return 0;
  }
  return 1;
}

int cty_plausible(const Cty *c, const char *call) {
  if (!c || !call) return 0;
  char up[PMAX * 2];
  int n = 0;
  for (; call[n] && n < (int)sizeof up - 1; n++) up[n] = (char)toupper((unsigned char)call[n]);
  up[n] = 0;
  if (find(c->pfx, c->nprefix, c->npfx, up)) return 1;     /* a listed call */
  char base[PMAX], look[PMAX];
  if (!split_call(up, base, look) || !shaped(base)) return 0;
  return cty_lookup(c, up, NULL);
}

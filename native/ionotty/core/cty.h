/* cty.h — the "country file" cty.dat (AD1C, www.country-files.com): call
 * prefixes and single calls → DXCC entity, CQ and ITU zone, continent.
 * IonoTTY uses it to tell a callsign that may well be real (structure and
 * prefix both fit) from one that no station can have.
 * GPL-3.0-or-later. */
#ifndef IONOTTY_CTY_H
#define IONOTTY_CTY_H

#ifdef __cplusplus
extern "C" {
#endif

typedef struct Cty Cty;

typedef struct {
  const char *name;     /* entity, e.g. "Czech Republic"                     */
  const char *prefix;   /* its main prefix, e.g. "OK" ('*': WAE/other list)  */
  const char *cont;     /* "EU", "NA", …                                     */
  int         cq, itu;  /* zones of this call (the file's overrides applied) */
} CtyInfo;

/* Load cty.dat (CT format). NULL when the file is missing or unreadable. */
Cty  *cty_load(const char *path);
/* Same from text in memory (tests). */
Cty  *cty_parse(const char *text);
int   cty_entities(const Cty *c);
/* The entity of a call (portable forms such as OK/DL1ABC, W1AW/4 and /P
 * handled); 0 when no prefix fits. */
int   cty_lookup(const Cty *c, const char *call, CtyInfo *out);
/* 1 when `call` is shaped like an amateur callsign (prefix, digit, suffix)
 * and its prefix is in the file. */
int   cty_plausible(const Cty *c, const char *call);
void  cty_free(Cty *c);

#ifdef __cplusplus
}
#endif
#endif

CC:=clang
CFLAGS:=-Wall -Wextra
LDFLAGS:=

all: run

run: main.run
	./$<

main.run: main.c
	$(CC) -o $@ $< $(CFLAGS) $(LDFLAGS)

clean:
	rm -vf *.run

.PHONY: all run clean

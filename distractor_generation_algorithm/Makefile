CC:=clang
CFLAGS:=-Wall -Wextra
LDFLAGS:=-lraylib -lm -lX11

all: run

run: main.run
	./$<

%.run: %.c
	$(CC) -o $@ $< $(CFLAGS) $(LDFLAGS)

clean:
	rm -vf *.run

.PHONY: all run clean

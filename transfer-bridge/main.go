// Copyright MyTermWindows contributors. MIT licensed.
// A transparent upstream trzsz filter. MyTerm owns the only ConPTY and SSH
// process. No VT parsing, console emulation, shell commands or timestamp output.
package main

import (
	"bufio"
	"encoding/binary"
	"fmt"
	"io"
	"os"
	"path/filepath"
	"strconv"
	"strings"
	"sync"

	"github.com/trzsz/trzsz-go/trzsz"
)

type frames struct {
	source    io.Reader
	remaining uint32
}

func (r *frames) Read(p []byte) (int, error) {
	if r.remaining == 0 {
		if err := binary.Read(r.source, binary.LittleEndian, &r.remaining); err != nil {
			return 0, err
		}
		if r.remaining == 0 {
			return 0, io.EOF
		}
		if r.remaining > 1024*1024 {
			return 0, fmt.Errorf("invalid stream frame")
		}
	}
	if uint32(len(p)) > r.remaining {
		p = p[:r.remaining]
	}
	n, err := r.source.Read(p)
	r.remaining -= uint32(n)
	return n, err
}

type output struct {
	io.Writer
	done chan struct{}
	once sync.Once
}

func (w *output) Close() error { w.once.Do(func() { close(w.done) }); return nil }

// Same configuration keys as the upstream CLI, applied through public APIs.
// Invalid preferences are reported on stderr, never injected into terminal output.
func configure(filter *trzsz.TrzszFilter) {
	home, err := os.UserHomeDir()
	if err != nil {
		return
	}
	file, err := os.Open(filepath.Join(home, ".trzsz.conf"))
	if err != nil {
		return
	}
	defer file.Close()
	seen := make(map[string]bool)
	scanner := bufio.NewScanner(file)
	for scanner.Scan() {
		line := strings.SplitN(scanner.Text(), "#", 2)[0]
		parts := strings.SplitN(line, "=", 2)
		if len(parts) != 2 {
			continue
		}
		name := strings.ToLower(strings.TrimSpace(parts[0]))
		value := strings.TrimSpace(parts[1])
		if name == "" || value == "" || seen[name] {
			continue
		}
		seen[name] = true
		var err error
		switch name {
		case "allowedautouploaddirs":
			err = filter.SetAllowedAutoUploadDirs(value)
		case "defaultuploadpath":
			err = filter.SetDefaultUploadPath(value)
		case "defaultdownloadpath":
			err = filter.SetDefaultDownloadPath(value)
		case "dragfileuploadcommand":
			filter.SetDragFileUploadCommand(value)
		case "progresscolorpair":
			filter.SetProgressColorPair(value)
		case "zmodemautorename":
			switch strings.ToLower(value) {
			case "on", "true", "yes", "1":
				filter.SetZmodemAutoRename(true)
			case "off", "false", "no", "0":
				filter.SetZmodemAutoRename(false)
			}
		}
		if err != nil {
			fmt.Fprintln(os.Stderr, "Invalid trzsz preference:", name)
		}
	}
}
func run() error {
	if len(os.Args) == 2 && os.Args[1] == "--version" {
		fmt.Println("MyTerm stream filter (trzsz-go 1.2.1)")
		return nil
	}
	if len(os.Args) != 3 {
		return fmt.Errorf("expected private data and size pipes")
	}
	// FILE_FLAG_OVERLAPPED is required for simultaneous pipe read/write.
	data, err := os.OpenFile(`\\.\pipe\`+os.Args[1], os.O_RDWR|0x40000000, 0)
	if err != nil {
		return err
	}
	defer data.Close()
	size, err := os.Open(`\\.\pipe\` + os.Args[2])
	if err != nil {
		return err
	}
	defer size.Close()
	out := &output{Writer: os.Stdout, done: make(chan struct{})}
	filter := trzsz.NewTrzszFilter(os.Stdin, out, data, &frames{source: data}, trzsz.TrzszOptions{TerminalColumns: 80, DetectDragFile: true})
	defer filter.Close()
	configure(filter)
	go func() {
		scanner := bufio.NewScanner(size)
		for scanner.Scan() {
			if scanner.Text() == "cancel" {
				filter.StopTransferringFiles(false)
				continue
			}
			if columns, err := strconv.ParseInt(scanner.Text(), 10, 32); err == nil && columns >= 2 && columns <= 500 {
				filter.SetTerminalColumns(int32(columns))
			}
		}
	}()
	<-out.done
	return nil
}
func main() {
	if err := run(); err != nil {
		fmt.Fprintln(os.Stderr, "MyTerm transfer filter:", err)
		os.Exit(1)
	}
}

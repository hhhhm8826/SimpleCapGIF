"""Build the pinned Windows toolchain in Ubuntu/WSL; never changes runtime trust hashes.

Run: python3 scripts/build-minimal-ffmpeg.py [--jobs 4]
Outputs stay below artifacts/minimal-ffmpeg. No system package installation is used.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import urllib.request


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--jobs', type=int, default=4)
    parser.add_argument('--reuse-configure', action='store_true', help='Reuse a completed candidate configuration only when its exact input manifest matches.')
    args = parser.parse_args()
    if args.jobs < 1:
        parser.error('--jobs must be positive')
    repo = Path(__file__).resolve().parent.parent
    manifest_path = repo / 'dependencies/ffmpeg-minimal.json'
    manifest_bytes = manifest_path.read_bytes()
    manifest = json.loads(manifest_bytes)
    root = repo / 'artifacts/minimal-ffmpeg'
    cache = root / 'downloads'
    tools = root / 'tools'
    prefix = root / 'prefix'
    for path in (root, cache, tools, prefix):
        path.mkdir(parents=True, exist_ok=True)
    package_identity = hashlib.sha256(json.dumps(manifest['toolPackages'], sort_keys=True).encode()).hexdigest()
    package_stamp = tools/'.package-set-sha256'
    if package_stamp.exists() and package_stamp.read_text().strip() != package_identity:
        raise RuntimeError('Pinned tool packages changed; use a clean workspace.')
    extract_tools = not package_stamp.exists()

    def run(command, cwd=root, env=None):
        print('RUN', *map(str, command), flush=True)
        subprocess.run(list(map(str, command)), cwd=cwd, env=env, check=True)

    for item in manifest['sources'] + manifest['toolPackages']:
        archive = cache / item['archive']
        if not archive.exists():
            temporary = archive.with_suffix(archive.suffix + '.download')
            urllib.request.urlretrieve(item['url'], temporary)
            if hashlib.sha256(temporary.read_bytes()).hexdigest() != item['sha256']:
                raise RuntimeError('Download SHA-256 mismatch: ' + item['archive'])
            temporary.rename(archive)
        if hashlib.sha256(archive.read_bytes()).hexdigest() != item['sha256']:
            raise RuntimeError('Cached SHA-256 mismatch: ' + item['archive'])
        if 'package' in item:
            if extract_tools:
                run(['dpkg-deb', '-x', archive, tools])
        else:
            source = root / 'sources' / item['name']
            stamp = source / '.source-sha256'
            if source.exists() and any(source.iterdir()) and not stamp.exists():
                raise RuntimeError('Unstamped source directory; choose a clean workspace: ' + str(source))
            if stamp.exists() and stamp.read_text().strip() != item['sha256']:
                raise RuntimeError('Source inputs changed; choose a clean workspace: ' + str(source))
            if not stamp.exists():
                source.mkdir(parents=True, exist_ok=True)
                run(['tar', '-xzf', archive, '--strip-components=1', '-C', source])
                stamp.write_text(item['sha256'] + '\n')
    package_stamp.write_text(package_identity+'\n')

    env = os.environ.copy()
    env['PATH'] = str(tools/'usr/bin') + os.pathsep + env['PATH']
    env['LD_LIBRARY_PATH'] = str(tools/'usr/lib/x86_64-linux-gnu') + ':' + str(tools/'lib/x86_64-linux-gnu')
    env['PKG_CONFIG_LIBDIR'] = str(prefix/'lib/pkgconfig')
    env['SOURCE_DATE_EPOCH'] = str(manifest['sourceDateEpoch'])
    env['revision'] = manifest['ffmpegSourceVersion']
    env['GIT_CEILING_DIRECTORIES'] = str(root/'sources')
    compiler = tools/'usr/bin/x86_64-w64-mingw32-gcc-posix'
    cmake = tools/'usr/bin/cmake'
    webp_build = root/'build-webp'
    run([cmake, '-S', root/'sources/libwebp', '-B', webp_build,
         '-DCMAKE_C_COMPILER='+str(compiler), '-DCMAKE_INSTALL_PREFIX='+str(prefix),
         *manifest['libwebpConfigure']], env=env)
    run([cmake, '--build', webp_build, '--parallel', args.jobs], env=env)
    run([cmake, '--install', webp_build], env=env)
    ffmpeg_build = root/'build-ffmpeg'
    ffmpeg_build.mkdir(exist_ok=True)
    if args.reuse_configure:
        previous = root/'output/build-inputs.json'
        if not previous.exists() or previous.read_bytes() != manifest_bytes:
            raise RuntimeError('Cannot reuse configure with different or missing build inputs.')
    else:
        run([root/'sources/ffmpeg/configure', '--prefix='+str(prefix),
             '--cc='+str(compiler), '--cross-prefix='+str(tools/'usr/bin/x86_64-w64-mingw32-'),
             '--windres='+str(tools/'usr/bin/x86_64-w64-mingw32-windres')+' --preprocessor='+str(compiler)
             + ''.join(' --preprocessor-arg='+argument for argument in manifest['windresPreprocessorArgs']),
             *manifest['ffmpegConfigure']], cwd=ffmpeg_build, env=env)
    configuration = (ffmpeg_build/'config.h').read_text() + (ffmpeg_build/'config_components.h').read_text()
    for component in manifest['requiredComponents']:
        if '#define CONFIG_'+component+' 1\n' not in configuration:
            raise RuntimeError('Required FFmpeg component was disabled: '+component)
    extra_version = next(value.split('=', 1)[1] for value in manifest['ffmpegConfigure'] if value.startswith('--extra-version='))
    run([root/'sources/ffmpeg/ffbuild/version.sh', root/'sources/ffmpeg', 'libavutil/ffversion.h', extra_version], cwd=ffmpeg_build, env=env)
    run(['make', 'REVISION='+manifest['ffmpegSourceVersion'], '-j'+str(args.jobs), 'ffmpeg.exe', 'ffprobe.exe'], cwd=ffmpeg_build, env=env)
    if manifest_path.read_bytes() != manifest_bytes:
        raise RuntimeError('Manifest changed during build; candidate is not eligible for packaging.')
    output = root/'output'
    output.mkdir(exist_ok=True)
    binaries = {}
    for name in ('ffmpeg.exe', 'ffprobe.exe'):
        target = output/name
        shutil.copyfile(ffmpeg_build/name, target)
        binaries[name] = dict(bytes=target.stat().st_size, sha256=hashlib.sha256(target.read_bytes()).hexdigest())
    (output/'build-inputs.json').write_bytes(manifest_bytes)
    report = dict(manifestSha256=hashlib.sha256(manifest_bytes).hexdigest(),
                  compiler=subprocess.check_output([compiler, '--version'], env=env, text=True).splitlines()[0],
                  binaries=binaries, configurationReused=args.reuse_configure, bitReproducibilityVerified=False)
    (output/'build-report.json').write_text(json.dumps(report, indent=2)+'\n')
    print(json.dumps(report, indent=2))


if __name__ == '__main__':
    main()

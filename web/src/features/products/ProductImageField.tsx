import { Button, Center, FileButton, Group, Image, Input, Stack, Text } from '@mantine/core';
import { IconPhoto, IconTrash, IconUpload } from '@tabler/icons-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { checkImageFile, IMAGE_TYPES, type ImageChange } from './rules';

/** A square thumbnail, or a grey placeholder when there is no image. */
export function ProductThumb({ src, alt, size = 40 }: { src: string | null; alt: string; size?: number }) {
  return src ? (
    <Image src={src} alt={alt} w={size} h={size} radius="sm" fit="contain" loading="lazy" bg="gray.0" />
  ) : (
    <Center w={size} h={size} bg="gray.1" style={{ borderRadius: 'var(--mantine-radius-sm)' }} aria-label="No image">
      <IconPhoto size={size * 0.5} color="var(--mantine-color-gray-5)" aria-hidden />
    </Center>
  );
}

export function ProductImageField({ currentUrl, value, onChange, error }: {
  currentUrl: string | null;
  value: ImageChange;
  onChange: (change: ImageChange) => void;
  /** An error from the server, if the last upload failed. */
  error?: string;
}) {
  const [pickError, setPickError] = useState<string | null>(null);
  const resetPicker = useRef<() => void>(null);

  // Preview a newly picked file without uploading it (a local object URL, freed when no longer shown).
  const pickedFile = value.kind === 'set' ? value.file : null;
  const pickedUrl = useMemo(() => (pickedFile ? URL.createObjectURL(pickedFile) : null), [pickedFile]);
  useEffect(() => () => { if (pickedUrl) URL.revokeObjectURL(pickedUrl); }, [pickedUrl]);

  const shown = value.kind === 'set' ? pickedUrl : value.kind === 'remove' ? null : currentUrl;

  const pick = (file: File | null) => {
    resetPicker.current?.(); // lets the same file be picked again after an error
    if (!file) return;
    const problem = checkImageFile(file);
    setPickError(problem);
    if (!problem) onChange({ kind: 'set', file });
  };

  return (
    <Input.Wrapper label="Image" description="JPG, PNG or WebP, up to 5 MB. It is shrunk to fit 600 × 600." error={pickError ?? error}>
      <Group mt={6} gap="md" align="center" wrap="nowrap">
        <ProductThumb src={shown} alt="Product image preview" size={88} />
        <Stack gap={6}>
          <Group gap="xs">
            <FileButton onChange={pick} accept={IMAGE_TYPES.join(',')} resetRef={resetPicker} inputProps={{ 'aria-label': 'Product image file' }}>
              {(props) => (
                <Button {...props} size="xs" variant="light" leftSection={<IconUpload size={14} />}>
                  {shown ? 'Replace image' : 'Choose image'}
                </Button>
              )}
            </FileButton>
            {shown && (
              <Button size="xs" variant="subtle" color="red" leftSection={<IconTrash size={14} />}
                onClick={() => { setPickError(null); onChange(currentUrl ? { kind: 'remove' } : { kind: 'keep' }); }}>
                Remove image
              </Button>
            )}
          </Group>
          {value.kind === 'set' && <Text size="xs" c="dimmed">{value.file.name}: saved with the product</Text>}
          {value.kind === 'remove' && <Text size="xs" c="dimmed">The image will be removed when you save.</Text>}
        </Stack>
      </Group>
    </Input.Wrapper>
  );
}

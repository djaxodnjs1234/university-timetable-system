Pretendard (https://github.com/orioncactus/pretendard)
Licensed under the SIL Open Font License 1.1.

Only Pretendard-Regular.otf is bundled. The SemiBold file declares its own family name
("Pretendard SemiBold"), so a "#Pretendard" reference would never load it - shipping it
would have added 1.5 MB that nothing could use. The 44 places that set
FontWeight="SemiBold" are rendered by DirectWrite from this single face.

To use the real SemiBold cut, add Pretendard-SemiBold.otf here and reference it as its own
resource: ms-appx:///Assets/Fonts/Pretendard-SemiBold.otf#Pretendard SemiBold

Redistributing the app must ship the full OFL.txt from the upstream project alongside this
file; it is not included here yet.

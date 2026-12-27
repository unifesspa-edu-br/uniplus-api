#!/usr/bin/env python3
"""Confere a distribuição dos projetos de teste."""
import importlib.util
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path
from unittest.mock import patch

ESPECIFICACAO = importlib.util.spec_from_file_location('partes', Path(__file__).with_name('partes-de-teste.py'))
partes = importlib.util.module_from_spec(ESPECIFICACAO)
ESPECIFICACAO.loader.exec_module(partes)


class PartesDeTesteTests(unittest.TestCase):
    def setUp(self):
        self.temporario = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporario.cleanup)
        self.raiz = Path(self.temporario.name)
        self.documento = ET.ElementTree(ET.fromstring('<Solution><Folder Name="/tests/" /></Solution>'))
        self.pasta = self.documento.getroot()[0]
        self.configuracao = {'primeira': ('PrimeiroTests',), 'segunda': ('SegundoTests',), 'demais': ()}
        self.patch = patch.object(partes, 'PARTES', self.configuracao)
        self.patch.start()
        self.addCleanup(self.patch.stop)
        self.adicionar('PrimeiroTests')
        self.adicionar('SegundoTests')

    def adicionar(self, nome, incluir=True, criar=True):
        caminho = f'tests/{nome}/{nome}.csproj'
        if incluir:
            ET.SubElement(self.pasta, 'Project', Path=caminho)
        if criar:
            arquivo = self.raiz / caminho
            arquivo.parent.mkdir(parents=True, exist_ok=True)
            arquivo.touch()
        return caminho

    def test_distribuir_projeto_novo_inclui_em_demais(self):
        caminho = self.adicionar('NovoTests')
        distribuicao = partes.distribuir(self.raiz, self.documento)
        self.assertEqual(distribuicao[caminho], 'demais')
        self.assertEqual(len(distribuicao), 3)

    def test_distribuir_projeto_de_apoio_inclui_em_demais(self):
        caminho = self.adicionar('Apoio')
        distribuicao = partes.distribuir(self.raiz, self.documento)
        self.assertEqual(distribuicao[caminho], 'demais')
        self.assertEqual(len(distribuicao), 3)

    def test_distribuir_projeto_fora_da_solucao_recusa(self):
        self.adicionar('NovoTests', incluir=False)
        with self.assertRaisesRegex(ValueError, 'ausentes da solução'):
            partes.distribuir(self.raiz, self.documento)

    def test_distribuir_projeto_ausente_no_disco_recusa(self):
        self.adicionar('NovoTests', criar=False)
        with self.assertRaisesRegex(ValueError, 'ausentes no disco'):
            partes.distribuir(self.raiz, self.documento)

    def test_distribuir_projeto_listado_ausente_recusa(self):
        self.configuracao['primeira'] = ('AusenteTests',)
        with self.assertRaisesRegex(ValueError, 'AusenteTests'):
            partes.distribuir(self.raiz, self.documento)

    def test_distribuir_projeto_em_duas_partes_recusa(self):
        self.configuracao['segunda'] = ('PrimeiroTests',)
        with self.assertRaisesRegex(ValueError, 'mais de uma parte'):
            partes.distribuir(self.raiz, self.documento)

    def test_distribuir_projeto_repetido_na_solucao_recusa(self):
        self.adicionar('PrimeiroTests')
        with self.assertRaisesRegex(ValueError, 'repetidos'):
            partes.distribuir(self.raiz, self.documento)


if __name__ == '__main__':
    unittest.main()

namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public class DocumentoDeIdentificacaoSeedTests
{
    [Fact]
    public void Seed_DocumentoDeIdentificacao_TemOitoOpcoesEProtegeNumero()
    {
        DadoCandidatoSeedItem escolha = DadoCandidatoSeed.Itens.Single(static f => f.Codigo == "DOCUMENTO_IDENTIFICACAO");
        escolha.Dominio.Should().Be(TipoDoDado.Opcao);
        escolha.FonteValores.Should().Be(FonteValoresDado.Catalogo);
        DadoValorDominioSeed.Itens.Where(v => v.DadoCandidatoId == escolha.Id).OrderBy(static v => v.Ordem).Select(static v => v.Codigo)
            .Should().Equal("RG", "CIN", "CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "PASSAPORTE", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR");
        DadoCandidatoSeed.Itens.Single(static f => f.Codigo == "DOCUMENTO_IDENTIFICACAO_NUMERO").ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Identificador);
        ConjuntoBasicoDaInscricao.Dados.Should().BeSubsetOf(DadoCandidatoSeed.Itens.Select(static f => f.Codigo));
    }
    [Fact]
    public void Seed_DadosDoConjuntoBasico_EstaoAtivos()
    {
        ConjuntoBasicoDaInscricao.Dados.Should().BeSubsetOf(DadoCandidatoSeed.Itens.Where(static item => item.Ativo).Select(static item => item.Codigo));
    }

    [Fact]
    public void Seed_OrgaoEmissorRG_TemListaExataNaOrdem()
    {
        ConferirOrgaos("RG_ORGAO_EMISSOR",
        [
            ("SSP", "Secretaria de Segurança Pública (SSP)"), ("PC", "Polícia Civil (PC)"),
            ("DETRAN", "Departamento Estadual de Trânsito (DETRAN)"), ("IFP", "Instituto Félix Pacheco (IFP)"),
            ("PM", "Polícia Militar (PM)"), ("CBM", "Corpo de Bombeiros Militar (CBM)"),
            ("EB", "Exército Brasileiro (EB)"), ("MB", "Marinha do Brasil (MB)"),
            ("FAB", "Força Aérea Brasileira (FAB)"), ("DPF", "Departamento de Polícia Federal (DPF)"),
            ("MRE", "Ministério das Relações Exteriores (MRE)"), ("OUTRO", "Outro"),
        ]);
    }

    [Fact]
    public void Seed_OrgaoEmissorCIN_TemListaExataNaOrdem()
    {
        ConferirOrgaos("CIN_ORGAO_EMISSOR",
        [
            ("SSP", "Secretaria de Segurança Pública (SSP)"), ("PC", "Polícia Civil (PC)"),
            ("DETRAN", "Departamento Estadual de Trânsito (DETRAN)"), ("IFP", "Instituto Félix Pacheco (IFP)"),
            ("PM", "Polícia Militar (PM)"), ("CBM", "Corpo de Bombeiros Militar (CBM)"),
            ("EB", "Exército Brasileiro (EB)"), ("MB", "Marinha do Brasil (MB)"),
            ("FAB", "Força Aérea Brasileira (FAB)"), ("DPF", "Departamento de Polícia Federal (DPF)"),
            ("MRE", "Ministério das Relações Exteriores (MRE)"), ("OUTRO", "Outro"),
        ]);
    }

    [Fact]
    public void Seed_OrgaoEmissorCNH_TemListaExataNaOrdem()
    {
        ConferirOrgaos("CNH_ORGAO_EMISSOR",
        [
            ("DETRAN", "Departamento Estadual de Trânsito (DETRAN)"), ("OUTRO", "Outro"),
        ]);
    }

    [Fact]
    public void Seed_OrgaoEmissorPASSAPORTE_TemListaExataNaOrdem()
    {
        ConferirOrgaos("PASSAPORTE_ORGAO_EMISSOR",
        [
            ("DPF", "Polícia Federal"), ("REPARTICAO_CONSULAR", "Repartição consular (consulado ou embaixada)"),
            ("MRE", "Ministério das Relações Exteriores (passaporte diplomático e oficial)"), ("OUTRO", "Outro"),
        ]);
    }

    [Fact]
    public void Seed_OrgaoEmissorCARTEIRADETRABALHO_TemListaExataNaOrdem()
    {
        ConferirOrgaos("CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR",
        [
            ("MTE", "Ministério do Trabalho e Emprego"), ("OUTRO", "Outro"),
        ]);
    }

    [Fact]
    public void Seed_OrgaoEmissorCARTEIRACONSELHOPROFISSIONAL_TemListaExataNaOrdem()
    {
        ConferirOrgaos("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR",
        [
            ("OAB", "Ordem dos Advogados do Brasil (OAB)"), ("CRM", "Conselho Regional de Medicina (CRM)"),
            ("CREA", "Conselho Regional de Engenharia e Agronomia (CREA)"), ("CRC", "Conselho Regional de Contabilidade (CRC)"),
            ("COREN", "Conselho Regional de Enfermagem (COREN)"), ("CRO", "Conselho Regional de Odontologia (CRO)"),
            ("CRF", "Conselho Regional de Farmácia (CRF)"), ("CRP", "Conselho Regional de Psicologia (CRP)"),
            ("CRN", "Conselho Regional de Nutricionistas (CRN)"), ("CREFITO", "Conselho Regional de Fisioterapia e Terapia Ocupacional (CREFITO)"),
            ("CRMV", "Conselho Regional de Medicina Veterinária (CRMV)"), ("CRBIO", "Conselho Regional de Biologia (CRBio)"),
            ("CRQ", "Conselho Regional de Química (CRQ)"), ("CRA", "Conselho Regional de Administração (CRA)"),
            ("CREF", "Conselho Regional de Educação Física (CREF)"), ("CRESS", "Conselho Regional de Serviço Social (CRESS)"),
            ("CAU", "Conselho de Arquitetura e Urbanismo (CAU)"), ("CRECI", "Conselho Regional de Corretores de Imóveis (CRECI)"),
            ("OUTRO", "Outro"),
        ]);
    }

    [Fact]
    public void Seed_OrgaoEmissorIDENTIDADEMILITAR_TemListaExataNaOrdem()
    {
        ConferirOrgaos("IDENTIDADE_MILITAR_ORGAO_EMISSOR",
        [
            ("EB", "Exército"), ("MB", "Marinha"),
            ("FAB", "Aeronáutica"), ("PM", "Polícia Militar"),
            ("CBM", "Corpo de Bombeiros Militar"), ("OUTRO", "Outro"),
        ]);
    }

    private static void ConferirOrgaos(string codigo, (string Codigo, string Descricao)[] esperados)
    {
        DadoCandidatoSeedItem dado = DadoCandidatoSeed.Itens.Single(item => item.Codigo == codigo);
        DadoCandidatoSeedItem rg = DadoCandidatoSeed.Itens.Single(static item => item.Codigo == "RG_ORGAO_EMISSOR");
        dado.Dominio.Should().Be(rg.Dominio);
        dado.FonteValores.Should().Be(rg.FonteValores);
        dado.ClassificacaoProtecao.Should().Be(rg.ClassificacaoProtecao);
        dado.FinalidadeTratamento.Should().Be(rg.FinalidadeTratamento);
        dado.HipoteseLegal.Should().Be(rg.HipoteseLegal);
        DadoValorDominioSeedItem[] valores = [.. DadoValorDominioSeed.Itens.Where(item => item.DadoCandidatoId == dado.Id).OrderBy(static item => item.Ordem)];
        valores.Select(static item => (item.Codigo, item.Descricao)).Should().Equal(esperados);
        valores.Select(static item => item.Ordem).Should().Equal(Enumerable.Range(0, esperados.Length));
        valores.Should().OnlyContain(static item => item.Ativo);
    }

    [Fact]
    public void Seed_DadosDoCandidato_TemIdentificadoresUnicos()
    {
        DadoCandidatoSeed.Itens.Select(static item => item.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Seed_NomeDoOrgaoEmissor_TemNomeEFormatoDeTexto()
    {
        DadoCandidatoSeedItem dado = DadoCandidatoSeed.Itens.Single(static item => item.Codigo == "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR");
        dado.Nome.Should().Be("Nome do órgão emissor");
        dado.Dominio.Should().Be(TipoDoDado.Texto);
        dado.Formato.Should().Be(FormatoTexto.Livre);
    }

    [Fact]
    public void Semantica_OpcoesForaDoCatalogo_Recusa()
    {
        DadoCandidatoSeedItem escolha = DadoCandidatoSeed.Itens.Single(static f => f.Codigo == "DOCUMENTO_IDENTIFICACAO");
        string[] valores = [.. DadoValorDominioSeed.Itens.Where(v => v.DadoCandidatoId == escolha.Id).Select(static v => v.Codigo)];
        DadoDoCatalogo dado = new(escolha.Codigo, escolha.Nome, escolha.Dominio, escolha.Cardinalidade, escolha.Origem,
            escolha.Binding, escolha.FonteValores, escolha.Escopo, true, [.. valores.Select(static v => new ValorDoCatalogo(v, v, true))], true);
        Dictionary<string, DadoDoCatalogo> catalogo = new(StringComparer.Ordinal) { [escolha.Codigo] = dado };
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(StringComparer.Ordinal)
        {
            [escolha.Codigo] = DescritorDadoCandidato.Criar(escolha.Codigo, TipoDominioDado.CategoricoEstatico, valores).Value!,
        };
        OpcoesPermitidas restricao = new([new OpcoesCondicionadas(null, ["RG", "INVALIDO"])]);
        ConferenciaNoCatalogo.SemanticaDasRestricoes(dado, TipoDeCampo.EscolhaUnica, new RegrasLidasDoCampo(null, null, [restricao], null), catalogo, vocabulario,
            new Dictionary<string, DominioDeValores>(StringComparer.Ordinal)).Select(static e => (e.Field, e.Error.Code))
            .Should().Equal(("restricoes[0].entradas[0].valores", "PredicadoDnf.ValorForaDoDominio"));
    }
}

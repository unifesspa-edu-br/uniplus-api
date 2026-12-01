namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A leitura do que o processo coleta devolve as opções declaradas agrupadas por dado, os dados em ordem
/// de código e as opções de cada dado pela ordem declarada, e a referência temporal dos dados como foi salva.
/// </summary>
public sealed class ProjecaoDaColetaTests
{
    private static readonly Guid FaseDeReferenciaId = new("01a0d640-0000-7000-8000-000000000c01");
    private static readonly DateOnly DataDeReferencia = new(2027, 2, 15);

    [Fact(DisplayName = "Processo sem opções declaradas devolve a lista de opções vazia")]
    public void ProjetarOpcoesDosDados_SemOpcoes_DevolveListaVazia()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("Processo sem opções", OrigemCandidatos.InscricaoPropria);

        ProjecaoDaColeta.ProjetarOpcoesDosDados(processo.OpcoesDosDados).Should().BeEmpty();
    }

    [Fact(DisplayName = "As opções declaradas saem agrupadas por dado, e os dados saem em ordem de código")]
    public void ProjetarOpcoesDosDados_VariosDados_AgrupaPorDadoEmOrdemDeCodigo()
    {
        ProcessoSeletivo processo = ProcessoComOpcoesDeDoisDados();

        IReadOnlyList<OpcoesDoDadoDto> dtos = ProjecaoDaColeta.ProjetarOpcoesDosDados(processo.OpcoesDosDados);

        dtos.Select(static d => d.DadoCodigo).Should().Equal("CIDADE_DE_PROVA", "IDIOMA_DA_PROVA");
        dtos[0].Opcoes.Should().HaveCount(2);
        dtos[1].Opcoes.Should().ContainSingle().Which.Codigo.Should().Be("INGLES");
    }

    [Fact(DisplayName = "As opções de cada dado saem na ordem recebida, com código e rótulo")]
    public void ProjetarOpcoesDosDados_OpcoesRecebidas_SaemNaMesmaOrdem()
    {
        ProcessoSeletivo processo = ProcessoComOpcoesDeDoisDados();

        OpcoesDoDadoDto cidades = ProjecaoDaColeta.ProjetarOpcoesDosDados(processo.OpcoesDosDados)[0];

        cidades.Opcoes.Should().Equal(
            new OpcaoDoDadoDto("ALTAMIRA", "Altamira"), new OpcaoDoDadoDto("MARABA", "Marabá"));
    }

    [Fact]
    public void ProjetarOpcoesDosDados_ComLimitesEParesVazios_ConservaConfiguracao()
    {
        OpcoesDoDado[] dados = [new("OUTRO", [], 2, 4), new("EDICOES_DO_ENEM", [Opcao("EDICOES_DO_ENEM", "2025", "ENEM 2025", 0)], null, null)];

        IReadOnlyList<OpcoesDoDadoDto> projetados = ProjecaoDaColeta.ProjetarOpcoesDosDados(dados);

        projetados[0].QuantidadeMinimaDeEscolhas.Should().Be(1);
        projetados[0].QuantidadeMaximaDeEscolhas.Should().BeNull();
        projetados[1].Opcoes.Should().BeEmpty();
        projetados[1].QuantidadeMinimaDeEscolhas.Should().Be(2);
        projetados[1].QuantidadeMaximaDeEscolhas.Should().Be(4);
    }

    [Fact]
    public void ProjetarOpcoesDosDados_SemMinimaOuMaxima_ExpõeZeroENuloNoJson()
    {
        OpcoesDoDadoDto dto = ProjecaoDaColeta.ProjetarOpcoesDosDados([new("OUTRO", [], null, null)])[0];
        JsonElement json = JsonSerializer.SerializeToElement(dto, JsonSerializerOptions.Web);

        json.GetProperty("quantidadeMinimaDeEscolhas").GetInt32().Should().Be(0);
        json.GetProperty("quantidadeMaximaDeEscolhas").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void Declaracao_ComOpcoesELimitesDaRaiz_ConservaConfiguracaoCompleta()
    {
        ProcessoSeletivo processo = ProcessoComOpcoesDeDoisDados();
        processo.DefinirOpcoesDoDado("VAZIO", [], 1, null,
            new(true, true, [], "Nome do dado"), Unifesspa.UniPlus.Selecao.Domain.Leiautes.CatalogoDeLeiautesDoInep.Padrao).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesDoDado("IDIOMA_DA_PROVA", [new OpcaoNoDocumento(0, "INGLES", "Inglês")], 0, 1,
            new(true, true, [], "Nome do dado"), Unifesspa.UniPlus.Selecao.Domain.Leiautes.CatalogoDeLeiautesDoInep.Padrao).IsSuccess.Should().BeTrue();
        IReadOnlyList<OpcoesDoDado> dados = processo.Declaracao().Coleta.OpcoesDosDados;
        OpcoesDoDado cidades = dados.Single(d => d.DadoCodigo == "CIDADE_DE_PROVA");
        cidades.Opcoes.Select(o => (o.Codigo, o.Rotulo, o.Ordem)).Should().Equal(
            ("ALTAMIRA", "Altamira", 0), ("MARABA", "Marabá", 1));
        ConferirIdiomaEVazio(dados);
    }

    private static void ConferirIdiomaEVazio(IReadOnlyList<OpcoesDoDado> dados)
    {
        OpcoesDoDado idioma = dados.Single(d => d.DadoCodigo == "IDIOMA_DA_PROVA");
        idioma.Opcoes.Select(o => (o.Codigo, o.Rotulo, o.Ordem)).Should().Equal(("INGLES", "Inglês", 0));
        idioma.QuantidadeMinimaDeEscolhas.Should().Be(0);
        idioma.QuantidadeMaximaDeEscolhas.Should().Be(1);
        OpcoesDoDado vazio = dados.Single(d => d.DadoCodigo == "VAZIO");
        vazio.Opcoes.Should().BeEmpty();
        vazio.QuantidadeMinimaDeEscolhas.Should().Be(1);
        vazio.QuantidadeMaximaDeEscolhas.Should().BeNull();
    }

    [Fact(DisplayName = "Sem referência temporal declarada a projeção devolve referência ausente")]
    public void ProjetarReferenciaTemporal_SemReferencia_DevolveNulo()
    {
        ProjecaoDaColeta.ProjetarReferenciaTemporal(null).Should().BeNull();
    }

    [Fact(DisplayName = "A referência temporal de data específica devolve o tipo e a data, sem fase")]
    public void ProjetarReferenciaTemporal_DataEspecifica_DevolveTipoEData()
    {
        ReferenciaTemporalDados referencia = ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, DataDeReferencia, null).Value!;

        ReferenciaTemporalDadosDto? dto = ProjecaoDaColeta.ProjetarReferenciaTemporal(referencia);

        dto.Should().Be(new ReferenciaTemporalDadosDto(CodigoComRotulo<ReferenciaTipo>.De(ReferenciaTipo.DataEspecifica), DataDeReferencia, null));
    }

    [Fact(DisplayName = "A referência temporal de fim de fase devolve o tipo e a fase, sem data")]
    public void ProjetarReferenciaTemporal_FimDeFase_DevolveTipoEFase()
    {
        ReferenciaTemporalDados referencia = ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, FaseDeReferenciaId).Value!;

        ReferenciaTemporalDadosDto? dto = ProjecaoDaColeta.ProjetarReferenciaTemporal(referencia);

        dto.Should().Be(new ReferenciaTemporalDadosDto(CodigoComRotulo<ReferenciaTipo>.De(ReferenciaTipo.FimFase), null, FaseDeReferenciaId));
    }

    private static ProcessoSeletivo ProcessoComOpcoesDeDoisDados()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("Processo com opções", OrigemCandidatos.InscricaoPropria);
        processo.DefinirOpcoesSemLimites("IDIOMA_DA_PROVA", [Opcao("IDIOMA_DA_PROVA", "INGLES", "Inglês", 1)]).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesSemLimites(
            "CIDADE_DE_PROVA",
            [Opcao("CIDADE_DE_PROVA", "ALTAMIRA", "Altamira", 2), Opcao("CIDADE_DE_PROVA", "MARABA", "Marabá", 1)]).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static OpcaoDoDado Opcao(string dado, string codigo, string rotulo, int ordem) =>
        OpcaoDoDado.Criar(dado, codigo, rotulo, ordem).Value!;
}

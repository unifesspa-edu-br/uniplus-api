namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DadosDasPessoasNaAnaliseTests
{
    private const string Ppi = "LB_PPI";
    private readonly CenarioDaIndicacao _cenario = new();

    [Fact(DisplayName = "A linha traz o nome de exibição e o número; sem nome na inscrição, o campo não vem")]
    public async Task Listar_ComESemNome_TrazOQueHouver()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        ConvocacaoView comNome = _cenario.QueEnviou(Ppi);
        ConvocacaoView semNome = _cenario.QueEnviou(Ppi);
        _cenario.ComNome(comNome, PersonasDeTeste.NomeSocialFernandaDrumond);

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;

        pagina.Itens.Select(static item => (item.ConvocacaoId, item.Nome)).Should()
            .BeEquivalentTo([(comNome.Id, PersonasDeTeste.NomeSocialFernandaDrumond), (semNome.Id, (string?)null)]);
        pagina.Itens.Should().OnlyContain(static item => item.NumeroInscricao.Length > 0 && item.Deficiencias == null);
    }

    [Fact(DisplayName = "Na avaliação biopsicossocial a linha traz o tipo de deficiência, e vazia quando nada foi informado")]
    public async Task Listar_Biopsicossocial_TrazADeficiencia()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AvaliacaoBiopsicossocial);
        ConvocacaoView informou = _cenario.QueEnviou(Ppi);
        ConvocacaoView naoInformou = _cenario.QueEnviou(Ppi);
        _cenario.ComDeficiencia(informou, "VISUAL");

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        ResumoDasConvocacoesDaAnaliseDto resumo = (await _cenario.ResumirAsync(banca.Id)).Value!;

        Deficiencias(pagina, informou).Should().Equal(new TipoDeDeficienciaNaAnaliseDto("VISUAL", "VISUAL"));
        Deficiencias(pagina, naoInformou).Should().BeEmpty();
        resumo.TiposDeDeficiencia!.Select(static tipo => tipo.Codigo).Should().Equal("FISICA", "VISUAL");
    }

    [Fact(DisplayName = "O tipo de deficiência tem o rótulo que o edital declara, igual na linha da pessoa e nas opções do filtro")]
    public async Task Listar_EditalComRotuloProprio_UsaOMesmoNomeNaLinhaENoFiltro()
    {
        const string rotulo = "Deficiência visual, inclusive visão monocular";
        _cenario.Dados.RotulosDeclarados.Add(OpcaoDoDado.Criar(AtendimentoEspecializado.DadoTipoDeficiencia, "VISUAL", rotulo, 1).Value!);
        BancaDaEtapa banca = Analise(TipoDeBanca.AvaliacaoBiopsicossocial);
        ConvocacaoView informou = _cenario.QueEnviou(Ppi);
        _cenario.ComDeficiencia(informou, "VISUAL");

        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        ResumoDasConvocacoesDaAnaliseDto resumo = (await _cenario.ResumirAsync(banca.Id)).Value!;

        TipoDeDeficienciaNaAnaliseDto visual = new("VISUAL", rotulo);
        Deficiencias(pagina, informou).Should().Equal(visual);
        resumo.TiposDeDeficiencia.Should().Equal(new TipoDeDeficienciaNaAnaliseDto("FISICA", "FISICA"), visual);
    }

    [Fact(DisplayName = "Fora da biopsicossocial a deficiência não é lida")]
    public async Task Listar_OutraAnalise_NaoLeDeficiencia()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        _cenario.ComDeficiencia(_cenario.QueEnviou(Ppi), "VISUAL");

        await _cenario.ListarAsync(banca.Id);

        await _cenario.Dados.Respostas.DidNotReceive().LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Is<RespostasPedidas>(pedidas => pedidas.Dados.Contains("TIPO_DEFICIENCIA")), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Só se lê quem é a pessoa de quem a página mostra")]
    public async Task Listar_EmPaginas_LeSoAsDaPagina()
    {
        BancaDaEtapa banca = Analise(TipoDeBanca.AnaliseDocumental);
        _cenario.QueEnviou(Ppi);
        _cenario.QueEnviou(Ppi);

        await _cenario.ListarAsync(banca.Id, limite: 1);

        await _cenario.Identificacao.Received(1).LerNomesAsync(
            _cenario.ProcessoId, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1), Arg.Any<CancellationToken>());
    }

    private static IReadOnlyList<TipoDeDeficienciaNaAnaliseDto> Deficiencias(
        PaginaDeConvocacoesDaAnalise pagina, ConvocacaoView convocacao) =>
        pagina.Itens.Single(item => item.ConvocacaoId == convocacao.Id).Deficiencias!;

    private BancaDaEtapa Analise(TipoDeBanca tipo)
    {
        BancaDaEtapa banca = _cenario.Banca("a", tipo, Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        return banca;
    }
}

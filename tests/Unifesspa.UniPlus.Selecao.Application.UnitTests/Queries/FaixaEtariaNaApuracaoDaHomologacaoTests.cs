namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FaixaEtariaNaApuracaoDaHomologacaoTests
{
    private static readonly Guid Inscricao = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();

    [Fact]
    public async Task Apurar_QuemInformouNascimentoComIdadeMinimaSemResultadoNoInep_NaoCumpreACondicao()
    {
        SituacaoDaCondicao situacao = await SituacaoAsync("1960-01-10");

        situacao.Should().Be(SituacaoDaCondicao.NaoCumprida);
    }

    [Fact]
    public async Task Apurar_QuemInformouNascimentoAbaixoDaIdadeMinimaSemResultadoNoInep_CumpreACondicao()
    {
        SituacaoDaCondicao situacao = await SituacaoAsync("1990-01-10");

        situacao.Should().Be(SituacaoDaCondicao.Cumprida);
    }

    private async Task<SituacaoDaCondicao> SituacaoAsync(string nascimento)
    {
        await _cenario.PrepararAsync(RegraPorFaixaEtaria(), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync([new("FAIXA_ETARIA", new DateOnly(2026, 1, 31), null)]);
        _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns([InscricoesDaApuracaoTests.Resumo(Inscricao) with { VersaoFormularioId = _cenario.VersaoId }]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[new(Inscricao, [EvidenciaDoRetornoDoInep.SemResultado(2024)])]);
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<RespostasLidas>)[Respostas(nascimento)]);
        PropostasDaHomologacao propostas = (await _cenario.Servico().ApurarAsync(
            _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [Inscricao], CenarioDosProdutosPrevistos.Agora)).Value!;
        return propostas.Propostas.Single().Alternativas[0][0].Situacao;
    }

    private static RegraDeHomologacaoDasInscricoes RegraPorFaixaEtaria()
    {
        PredicadoDnf enquadramento = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("FAIXA_ETARIA", Operador.MaiorIgual, JsonSerializer.SerializeToElement(60)).Value!)]).Value!;
        CondicaoDeHomologacao condicao = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2024, null, enquadramento).Value!;
        return CenarioDaApuracaoDaHomologacao.Regra(CenarioDaApuracaoDaHomologacao.Alternativa(condicao));
    }

    private RespostasLidas Respostas(string nascimento) => new(Inscricao, 1, FormularioDaInscricao.Reidratar(_cenario.VersaoId,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio));
}

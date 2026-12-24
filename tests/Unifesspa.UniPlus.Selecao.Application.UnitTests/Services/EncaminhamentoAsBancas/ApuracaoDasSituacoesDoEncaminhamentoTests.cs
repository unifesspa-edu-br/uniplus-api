namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ApuracaoDasSituacoesDoEncaminhamentoTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private readonly CenarioDoEncaminhamento _cenario = new();

    [Fact(DisplayName = "Quem foi a todas as análises está encaminhado, e quem falta ir a alguma espera")]
    public async Task Apurar_Convocados_SeparaPelaBanca()
    {
        BancaDaEtapa entrevista = _cenario.Banca("entrevista", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ppi)),
            CenarioDoEncaminhamento.Etapa(2, entrevista));
        ConvocacaoView encaminhada = _cenario.QueEnviou(Ppi);
        await _cenario.EncaminharAsync(encaminhada);
        _cenario.SemComposicao(entrevista);
        ConvocacaoView espera = _cenario.QueEnviou(Ppi);
        await _cenario.EncaminharAsync(espera);

        IReadOnlyDictionary<Guid, ApuracaoDoEncaminhamento> apuradas = await ApurarAsync(encaminhada, espera);

        apuradas.Values.Select(static a => (a.ConvocacaoId, a.Situacao)).Should().BeEquivalentTo(
            [(encaminhada.Id, SituacaoDoEncaminhamento.Encaminhada), (espera.Id, SituacaoDoEncaminhamento.EsperandoBanca)]);
        apuradas.Values.Should().OnlyContain(static a => a.Causas.Count == 0);
    }

    [Fact(DisplayName = "A análise cuja banca é indicada por uma pessoa conta como espera, embora o sistema não a distribua")]
    public async Task Apurar_IndicacaoManual_EsperaBanca()
    {
        BancaDaEtapa biopsicossocial = _cenario.Banca("biopsicossocial", TipoDeBanca.AvaliacaoBiopsicossocial, Pcd);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, biopsicossocial));
        _cenario.NoManual(biopsicossocial);
        ConvocacaoView convocacao = _cenario.QueEnviou(Pcd);
        (await _cenario.EncaminharAsync(convocacao)).Should().Be(new ResultadoDoEncaminhamento(0, 0, 0, 0));

        (await ApurarAsync(convocacao))[convocacao.Id].Situacao.Should().Be(SituacaoDoEncaminhamento.EsperandoBanca);
    }

    [Fact(DisplayName = "A etapa que os dados não decidem e a modalidade sem banca no edital impedem determinar, mesmo com outra análise já encaminhada")]
    public async Task Apurar_DadosOuEditalInsuficientes_NaoDeterminaComAsCausas()
    {
        _cenario.ComEtapas(
            CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("entrevista", TipoDeBanca.Entrevista, Ppi)),
            CenarioDoEncaminhamento.Etapa(2, _cenario.Banca("so_pcd", TipoDeBanca.Heteroidentificacao, Pcd)),
            CenarioDoEncaminhamento.EtapaDe(3, ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Deficiencia, Operador.Igual, "FISICA"),
                _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ppi)));
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);
        await _cenario.EncaminharAsync(convocacao);

        ApuracaoDoEncaminhamento apurada = (await ApurarAsync(convocacao))[convocacao.Id];

        apurada.Situacao.Should().Be(SituacaoDoEncaminhamento.NaoDeterminada);
        apurada.Causas.Should().Equal(
            CausaDaIndeterminacao.DadosDaInscricaoNaoDizemSePassaPelaEtapa, CausaDaIndeterminacao.EditalSemBancaParaAModalidade);
    }

    [Fact(DisplayName = "Cada pessoa é apurada pela própria modalidade, e quem não passa por análise nenhuma nada espera")]
    public async Task Apurar_ModalidadesDiferentes_CadaUmaPelaSua()
    {
        BancaDaEtapa banca = _cenario.Banca("so_de_pcd", TipoDeBanca.Entrevista, Pcd);
        _cenario.SemComposicao(banca);
        _cenario.ComEtapas(CenarioDoEncaminhamento.EtapaDe(1, BancasDaChamadaDeTeste.Convocado(Pcd), banca));
        ConvocacaoView ppi = _cenario.QueEnviou(Ppi);
        ConvocacaoView pcd = _cenario.QueEnviou(Pcd);

        IReadOnlyDictionary<Guid, ApuracaoDoEncaminhamento> apuradas = await ApurarAsync(ppi, pcd);

        apuradas[ppi.Id].Situacao.Should().Be(SituacaoDoEncaminhamento.Encaminhada);
        apuradas[pcd.Id].Situacao.Should().Be(SituacaoDoEncaminhamento.EsperandoBanca);
    }

    [Fact(DisplayName = "Convocações de chamadas diferentes não se apuram juntas")]
    public async Task Apurar_DuasChamadas_Recusa()
    {
        Func<Task> apuracao = () => ApurarAsync(_cenario.Convocada(Ppi), _cenario.Convocada(Ppi) with { ChamadaId = Guid.CreateVersion7() });

        await apuracao.Should().ThrowAsync<ArgumentException>();
        (await ApurarAsync()).Should().BeEmpty();
    }

    private async Task<IReadOnlyDictionary<Guid, ApuracaoDoEncaminhamento>> ApurarAsync(params ConvocacaoView[] convocacoes) =>
        (await _cenario.Analises().ApurarSituacoesAsync(convocacoes, await _cenario.LugaresAsync(), CancellationToken.None)).Value!;
}

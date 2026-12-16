namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DeclaracoesAusentesNaRetificacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retificar_DeclaracoesAusentesNaVersaoPublicado_ExigeApenasNaFaseNaoIniciada(bool iniciada)
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(iniciada);

        (Result resultado, _) = await cenario.RetificarAsync();

        (string? Field, string Code)[] recusas = resultado.Errors.Where(static e => e.Error.Code is "Banca.ModalidadeDaConvocacaoObrigatoria" or "Etapa.CondicaoDoPublicoObrigatoria")
            .Select(static e => (e.Field, e.Error.Code)).ToArray();
        if (iniciada)
            recusas.Should().BeEmpty();
        else
            recusas.Should().Contain(("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"))
                .And.Contain(("/etapas/1/bancas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"))
                .And.Contain(("/etapas/1/condicaoDoPublico", "Etapa.CondicaoDoPublicoObrigatoria"));
    }
    [Fact]
    public async Task PainelDoRascunho_FaseIniciadaComAusencia_MostraUmaVezComoMantida()
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(iniciada: true);
        ProcessoSeletivo processo = cenario.Processo;
        DateTimeOffset agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        PrimeiraPublicacaoDoRascunho origem = new(new InstanteDoComando(agora, DateOnly.FromDateTime(agora.DateTime)),
            processo.Declaracao().Origem, [], processo.Declaracao().Coleta.OpcoesDosDados);

        ConformidadeProcessoSeletivoDto painel = await cenario.Servicos.Avaliacao()
            .AvaliarAntesDaPrimeiraPublicacaoAsync(processo, origem, CancellationToken.None);

        painel.Itens.Where(static item => item.Mensagem.Contains("mantida ausente", StringComparison.Ordinal))
            .Should().ContainSingle().Which.Ok.Should().BeTrue();
    }

    private static CenarioDeRetificacaoPublicada CriarCenario(bool iniciada)
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("primeira").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), [], BancasDeTeste.Regra());
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", [banca], out _);
        EtapaProcesso etapa = FalhaDeLeituraERecusasEstruturaisTests.AcrescentarEtapa(processo);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        foreach (IdentidadeDaBanca identidade in processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, null, []));
        etapa.DefinirCondicaoDoPublico(null);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        cenario.ComConfiguracaoPublicadaDoProcesso();
        if (iniciada) MarcarIniciada(cenario, processo.CronogramaFases.Single());
        return cenario;
    }

    private static void MarcarIniciada(CenarioDeRetificacaoPublicada cenario, FaseCronograma fase) =>
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));

}

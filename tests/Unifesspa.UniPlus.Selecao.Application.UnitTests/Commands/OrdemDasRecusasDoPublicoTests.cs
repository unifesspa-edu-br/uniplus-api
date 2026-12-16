namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OrdemDasRecusasDoPublicoTests
{
    [Fact]
    public async Task Publicar_DeclaracoesECompetenciasInvalidas_OrdenaTodasAsRecusas()
    {
        ProcessoSeletivo processo = Processo();
        processo.CronogramaFases[0].BancasRequeridas.Take(2).Select(b => b.Chave.Valor).Should().Equal("primeira", "segunda");
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        servicos.Modalidades.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([CadastrosVivos.Modalidade("AC"), CadastrosVivos.Modalidade("LB_PPI")]);
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        ConferirOrdem(resultado);
    }

    private static void ConferirOrdem(Result resultado)
    {
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/etapas/1/bancas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/etapas/0/condicaoDoPublico", "Etapa.CondicaoDoPublicoObrigatoria"),
            ("/etapas/1/condicaoDoPublico", "Etapa.CondicaoDoPublicoImpossivel"),
            ("/cronograma/fases/0/bancasRequeridas/1/modalidadesDaConvocacao/0", "Banca.ModalidadeForaDoPublico"),
            ("/cronograma/fases/1/bancasRequeridas/0/modalidadesDaConvocacao/0", "Banca.ModalidadeForaDoPublico"),
            ("/etapas/2/bancas/0/modalidadesDaConvocacao/0", "Banca.ModalidadeForaDoPublico"),
            ("/cronograma/fases/1/bancasRequeridas", "Banca.ModalidadeSemAtendimento"),
            ("/etapas/2/bancas", "Banca.ModalidadeSemAtendimento"),
            ("/cronograma/fases/0/tiposDeDecisao", "MotivoDeDecisao.TipoDeDecisaoNaoDeclarado"),
            ("/cronograma/fases/1/tiposDeDecisao", "MotivoDeDecisao.TipoDeDecisaoNaoDeclarado"));
    }

    private static ProcessoSeletivo Processo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo fictício", [BancaDaFase("primeira"), BancaDaFase("segunda")], out _);
        AcrescentarFase(processo);
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir()]).IsSuccess.Should().BeTrue();
        EtapaProcesso impossivel = FalhaDeLeituraERecusasEstruturaisTests.AcrescentarEtapa(processo);
        EtapaProcesso cobertura = EtapaDeCobertura();
        processo.DefinirEtapas([.. processo.Etapas, cobertura], new([new(cobertura.Bancas.Single().Chave,
            [ModalidadeDaConvocacaoCopiada.Criar("LB_PPI", CadastrosVivos.IdentidadeDe("LB_PPI"))], [])])).IsSuccess.Should().BeTrue();
        processo.Etapas[0].DefinirCondicaoDoPublico(null);
        impossivel.DefinirCondicaoDoPublico(CorImpossivel());
        Declarar(processo, "primeira", null);
        Declarar(processo, "segunda", "LB_PPI");
        Declarar(processo, "banca", null);
        return processo;
    }

    private static void AcrescentarFase(ProcessoSeletivo processo)
    {
        BancaRequerida banca = BancaDaFase("outra_fase");
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("outra_fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "OUTRA_FASE", OrigemDataFase.NoEdital, false, false, false, false),
            new(2, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
            new([], null), [banca]).Value!;
        ConferenciasDasBancasPorChave conferencias = new([.. processo.IdentidadesDasBancas.Select(i => i.ComoDeclarada()),
            new(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("LB_PPI", CadastrosVivos.IdentidadeDe("LB_PPI"))], [])]);
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, fase], [], conferencias).IsSuccess.Should().BeTrue();
    }

    private static BancaRequerida BancaDaFase(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false), [], BancasDeTeste.Regra());

    private static EtapaProcesso EtapaDeCobertura()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONF", "Conferência", new(false, false, false, false, true)).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("cobertura").Value!, new("Cobertura", CaraterEtapa.Conferencia, tipo, 3, "RESULTADO_FINAL"), new(null, null, null, null, null, null, null)).Value!;
        TipoDeBancaCopiado tipoBanca = new(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", PapelDaBanca.ConfereEPedeReenvio, false, false, []);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("cobertura_banca").Value!, tipoBanca, BancasDeTeste.Regra())]);
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        return etapa;
    }

    private static void Declarar(ProcessoSeletivo processo, string chave, string? codigo)
    {
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(b => b.Chave.Valor == chave);
        identidade.ConciliarDeclaracao(new(identidade.Chave, codigo is null ? null : [ModalidadeDaConvocacaoCopiada.Criar(codigo, CadastrosVivos.IdentidadeDe(codigo))], []));
    }

    private static PredicadoDnf CorImpossivel() => PredicadoDnf.CriarDeCondicoesAgrupadas([
        (0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!),
        (0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PARDA")).Value!),
    ]).Value!;
}

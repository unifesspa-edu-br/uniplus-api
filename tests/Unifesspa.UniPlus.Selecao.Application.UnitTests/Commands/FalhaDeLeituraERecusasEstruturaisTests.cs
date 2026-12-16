namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FalhaDeLeituraERecusasEstruturaisTests
{
    [Fact]
    public async Task Retificacao_UnidadeRemovidaECondicaoAusente_AcumulaNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = ComUnidadeRemovida();
        cenario.Processo.Etapas.Single().DefinirCondicaoDoPublico(null);
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("/etapas/0/condicaoDoPublico", "Etapa.CondicaoDoPublicoObrigatoria"));
    }

    [Fact]
    public async Task Retificacao_UnidadeRemovida_RecusaSomenteALeitura()
    {
        CenarioDeRetificacaoPublicada cenario = ComUnidadeRemovida();
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"));
    }

    [Fact]
    public async Task Retificacao_UnidadeRemovidaEVinculoInvalido_AcumulaNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = ComUnidadeRemovida();
        cenario.Processo.CronogramaFases[0].RetificarPreAnalise("ausente");
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("/cronograma/fases/0/etapaDePreAnaliseChave", "ProcessoSeletivo.VinculoDePreAnaliseIncoerente"));
    }

    [Fact]
    public async Task Retificacao_UnidadeRemovidaEBancaIncompativel_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = DadoCitadoDeTeste.ProcessoQueColetaODado(false);
        EtapaProcesso etapa = AcrescentarEtapa(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo));
        cenario.ComUnidadesVivas();
        TornarBancaIncompativel(etapa);
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("/etapas/1/bancas/0/tipoBancaCodigo", "Banca.PapelIncompativelComEtapaDeConferencia"));
    }

    [Fact]
    public async Task Retificacao_UnidadeRemovidaEMinimoDeBancas_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = DadoCitadoDeTeste.ProcessoQueColetaODado(false);
        EtapaProcesso etapa = AcrescentarEtapa(processo);
        BancaRequerida banca = PrepararBancaDaFase(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo));
        cenario.ComUnidadesVivas();
        ExigirDuasBancasNaFase(processo.CronogramaFases[0], banca);
        ExigirDuasBancas(etapa);
        DeclararModalidadeNasBancas(processo, cenario.Servicos);
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("/cronograma/fases/0/bancasRequeridas/0", "Banca.TipoExigeMaisDeUmaBanca"),
            ("/etapas/1/bancas/0", "Banca.TipoExigeMaisDeUmaBanca"));
    }

    private static BancaRequerida PrepararBancaDaFase(ProcessoSeletivo processo)
    {
        BancaRequerida banca = BancaDaFase(exigeDuas: false);
        processo.CronogramaFases[0].IncluirBancas([banca]);
        processo.DefinirEtapas([.. processo.Etapas], new([])).IsSuccess.Should().BeTrue();
        foreach (IdentidadeDaBanca identidade in processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], []));
        return banca;
    }

    private static void DeclararModalidadeNasBancas(ProcessoSeletivo processo, ServicosDoCongelamentoDeTeste servicos)
    {
        foreach (IdentidadeDaBanca identidade in processo.IdentidadesDasBancas)
            identidade.ConciliarDeclaracao(new(identidade.Chave, [ModalidadeDaConvocacaoCopiada.Criar("LB_PPI", Guid.CreateVersion7())], []));
        servicos.Modalidades.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([CadastrosVivos.Modalidade("LB_PPI")]);
    }

    private static BancaRequerida BancaDaFase(bool exigeDuas) => BancaRequerida.Criar(
        ChaveLocal.Criar("analise").Value!, TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental,
            PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: exigeDuas), [], BancasDeTeste.Regra());

    private static void ExigirDuasBancasNaFase(FaseCronograma fase, BancaRequerida anterior)
    {
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental,
            PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: true);
        BancaRequerida alterada = BancaRequerida.Criar(anterior.Chave, tipo, [], BancasDeTeste.Regra(), anterior.Id);
        FaseCronograma copia = FasesDoCronogramaDeTeste.CopiaDaFase(fase);
        copia.IncluirBancas([.. fase.BancasRequeridas.Where(banca => banca.Id != anterior.Id), alterada]);
        fase.AtualizarDe(copia, [.. fase.Produtos]);
    }

    internal static void ExigirDuasBancas(EtapaProcesso etapa)
    {
        BancaDaEtapa anterior = etapa.Bancas.Single();
        TipoDeBancaCopiado tipo = new(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", PapelDaBanca.ConfereEPedeReenvio, true, false, []);
        etapa.DefinirBancas([BancaDaEtapa.ReconstruirDosDadosSalvos(anterior.Chave, anterior.Id, tipo, BancasDeTeste.Regra())]);
    }

    internal static EtapaProcesso AcrescentarEtapa(ProcessoSeletivo processo)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONF", "Conferência", new(false, false, false, false, true)).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("conferencia").Value!, new("Conferência", CaraterEtapa.Conferencia, tipo, 2, "RESULTADO_FINAL"), new(null, null, null, null, null, null, null)).Value!;
        TipoDeBancaCopiado banca = new(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", PapelDaBanca.ConfereEPedeReenvio, false, false, []);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value!, banca, BancasDeTeste.Regra())]);
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        processo.DefinirEtapas([.. processo.Etapas, etapa], new([new(etapa.Bancas.Single().Chave,
            [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], [])])).IsSuccess.Should().BeTrue();
        return etapa;
    }

    internal static void TornarBancaIncompativel(EtapaProcesso etapa)
    {
        BancaDaEtapa anterior = etapa.Bancas.Single();
        TipoDeBancaCopiado banca = new(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", PapelDaBanca.AvaliaOMerito, false, false, []);
        etapa.DefinirBancas([BancaDaEtapa.ReconstruirDosDadosSalvos(anterior.Chave, anterior.Id, banca, BancasDeTeste.Regra())]);
    }

    private static CenarioDeRetificacaoPublicada ComUnidadeRemovida()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComUnidadesVivas();
        return cenario;
    }
}

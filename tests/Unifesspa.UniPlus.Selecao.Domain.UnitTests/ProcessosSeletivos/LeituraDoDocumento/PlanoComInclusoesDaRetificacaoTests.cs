namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class PlanoComInclusoesDaRetificacaoTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_PartesNovas_AcrescentaSemAlterarExistentes()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma[] fases = [.. processo.CronogramaFases];
        EtapaProcesso[] etapas = [.. processo.Etapas];
        InclusoesLidas inclusoes = LerInclusoes(processo.Declaracao());
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null, inclusoes)).IsSuccess.Should().BeTrue();
        processo.CronogramaFases.Should().Equal([.. fases, .. inclusoes.Fases]);
        processo.Etapas.Should().Equal([.. etapas, .. inclusoes.Etapas]);
        processo.CronogramaFases[0].Id.Should().Be(fases[0].Id);
        processo.Etapas[0].Id.Should().Be(etapas[0].Id);
        inclusoes.Fases.Single().Ordem.Should().BeGreaterThan(fases.Max(f => f.Ordem));
        inclusoes.Etapas.Single().Ordem.Should().BeGreaterThan(etapas.Max(e => e.Ordem));
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemInclusoes_PreservaColecoes()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma[] fases = [.. processo.CronogramaFases];
        EtapaProcesso[] etapas = [.. processo.Etapas];
        processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
        processo.CronogramaFases.Should().Equal(fases);
        processo.Etapas.Should().Equal(etapas);
    }

    [Fact]
    public void Ler_ExigenciaCitaEtapaIncluida_ResolveIdentificador()
    {
        ConfiguracaoDeclarada configuracao = NovoProcessoPublicado(Relogio(), out _).Declaracao();
        InclusoesLidas inclusoes = LerInclusoes(configuracao);
        DeclaracoesDoDocumento documento = Documento() with { Exigencias = new([Exigencia(0, "nova_exigencia", fase: "fase_nova", etapa: "etapa_nova")], []) };
        ExigenciasLidas exigencias = ExigenciasDaRetificacao.Ler(documento, CadastrosDasExigencias(),
            configuracao.ComPartesIncluidas(inclusoes.Fases, inclusoes.Etapas), new Dictionary<string, Guid>());
        exigencias.Exigencias.DocumentosExigidos.Single().ExigidoNaEtapaId.Should().Be(inclusoes.Etapas.Single().Id);
    }

    [Fact]
    public void Reunir_RecusasDasInclusoesEExigencias_PreservaPonteiros()
    {
        ConfiguracaoDeclarada configuracao = NovoProcessoPublicado(Relogio(), out _).Declaracao();
        DeclaracoesDoDocumento documento = Documento(Fase(4, "nova", "AUSENTE")) with
        { Exigencias = new([Exigencia(2, "nova_exigencia", tipo: "AUSENTE", fase: null)], []) };
        InclusoesLidas inclusoes = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        ExigenciasLidas exigencias = ExigenciasDaRetificacao.Ler(documento, CadastrosDasExigencias(), configuracao, new Dictionary<string, Guid>());
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir([inclusoes.Origem, exigencias.Origem]);
        origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/cronograma/fases/4/tipoFaseCodigo");
        origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/documentosExigidos/exigencias/2/tipoDocumentoCodigo");
        ItensDaConferencia(configuracao, origem).Should().Contain(c => c.Contains("/cronograma/fases/4/tipoFaseCodigo", StringComparison.Ordinal));
        ItensDaConferencia(configuracao, origem).Should().Contain(c => c.Contains("/documentosExigidos/exigencias/2/tipoDocumentoCodigo", StringComparison.Ordinal));
    }

    private static IEnumerable<string> ItensDaConferencia(ConfiguracaoDeclarada configuracao, OrigemNoDocumento origem) =>
        ItensDasPartesRecusadas.Itens(configuracao.ComOrigemDoDocumento(origem)).Select(item => item.Codigo);

    private static InclusoesLidas LerInclusoes(ConfiguracaoDeclarada configuracao) => InclusoesDaRetificacao.Ler(
        Documento(Fase(0, "fase_nova", "RESULTADO")) with { Etapas = [Etapa(0, "etapa_nova", fase: "fase_nova")] },
        CadastrosCompletos(), configuracao);

    private static CadastrosCitadosNoDocumento CadastrosCompletos()
    {
        CadastrosCitadosNoDocumento fases = Cadastros();
        CadastrosCitadosNoDocumento etapas = CadastrosDasEtapas();
        return new(LidoEm) { TiposFase = fases.TiposFase, Unidades = fases.Unidades, TiposDeEtapa = etapas.TiposDeEtapa, Catalogo = etapas.Catalogo };
    }
}

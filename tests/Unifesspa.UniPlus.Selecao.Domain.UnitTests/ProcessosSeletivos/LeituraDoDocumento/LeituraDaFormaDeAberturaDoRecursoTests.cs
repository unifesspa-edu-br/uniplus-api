namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>A forma de abertura do recurso da fase e a do recurso da etapa entram como declaradas; a desconhecida deixa o recurso de fora e acumula com as demais recusas, na ordem da leitura.</summary>
public sealed class LeituraDaFormaDeAberturaDoRecursoTests
{
    private const string Codigo = "RESULTADO_PRELIMINAR_CONSOLIDADO";
    private const string CodigoDoErro = AberturaDoRecursoErrorCodes.FormaDeAberturaDesconhecida;

    private static readonly ParametrosDeclaradosDoRecurso Prazo = ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis);

    private static FaseNoDocumento FaseComForma(string? forma, ParametrosDeclaradosDoRecurso? parametros = null) =>
        Fase(0, "resultado", "RESULTADO").Publicando(Preliminar(0, AtoDoResultado)) with
        {
            RegraDeRecurso = new(
                new(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1"), AtoDoResultado,
                (parametros ?? Prazo) with { FormaDeAberturaDoRecurso = forma }, []),
        };

    private static EtapasLidas EtapaComForma(string? forma, ParametrosDeclaradosDoRecurso? parametros = null) =>
        Ler(Etapa(0, "prova", fase: FaseDaAvaliacao).Publicando(Preliminar(0, AtoDoResultado))
            .ComRecursos(Recurso(0).ComParametros((parametros ?? Prazo) with { FormaDeAberturaDoRecurso = forma })));

    [Fact(DisplayName = "O recurso da fase com o código oficial entra com a forma")]
    public void Fase_Valida_EntraComAForma()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseComForma(Codigo)));

        lidos.Cronograma.CronogramaFases.Single().RegraRecurso!.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        lidos.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O recurso da fase com o código oficial entra com a forma")]
    public void Fase_Valida_EntraComAForma_PorBanca()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseComForma("RESULTADO_POR_BANCA")));

        lidos.Cronograma.CronogramaFases.Single().RegraRecurso!.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
        lidos.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O recurso da fase sem a forma entra sem ela e sem recusa")]
    public void Fase_Ausente_EntraSemForma()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseComForma(null)));

        lidos.Cronograma.CronogramaFases.Single().RegraRecurso!.Parametros.FormaDeAbertura.Should().BeNull();
        lidos.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Theory(DisplayName = "A forma desconhecida da fase é recusada no campo da forma, citando o valor, e deixa o recurso de fora")]
    [InlineData("OUTRA_FORMA")]
    public void Fase_Desconhecida_RecusaCitandoOValor(string forma)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseComForma(forma)));

        lidos.Cronograma.CronogramaFases.Single().RegraRecurso.Should().BeNull();
        PartesRecusadas(lidos).Should().Equal(("/cronograma/fases/0/regraRecurso/formaDeAberturaDoRecurso", CodigoDoErro));
        Mensagens(lidos).Single().Should().Contain($"\"{forma}\"");
    }

    [Fact(DisplayName = "A forma desconhecida da fase acumula com o prazo recusado, na ordem dos parâmetros")]
    public void Fase_DesconhecidaEPrazoInvalido_AcumulaNaOrdem()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseComForma(
            "OUTRA_FORMA", Prazo with { PrazoDeInterposicao = new PrazoDeclarado(0m, "DIAS_UTEIS") })));

        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/regraRecurso/prazoValor", "RegraRecursoFase.PrazoNaoPositivo"),
            ("/cronograma/fases/0/regraRecurso/formaDeAberturaDoRecurso", CodigoDoErro));
    }

    [Fact(DisplayName = "O recurso da etapa com o código oficial entra com a forma")]
    public void Etapa_Valida_EntraComAForma()
    {
        EtapasLidas lidas = EtapaComForma(Codigo);

        lidas.Etapas.Single().Recursos.Single().Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        PartesRecusadas(lidas).Should().BeEmpty();
    }

    [Fact(DisplayName = "O recurso da etapa com o código oficial entra com a forma")]
    public void Etapa_Valida_EntraComAForma_PorBanca()
    {
        EtapasLidas lidas = EtapaComForma("RESULTADO_POR_BANCA");

        lidas.Etapas.Single().Recursos.Single().Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
        PartesRecusadas(lidas).Should().BeEmpty();
    }

    [Fact(DisplayName = "O recurso da etapa sem a forma entra sem ela e sem recusa")]
    public void Etapa_Ausente_EntraSemForma()
    {
        EtapasLidas lidas = EtapaComForma(null);

        lidas.Etapas.Single().Recursos.Single().Parametros.FormaDeAbertura.Should().BeNull();
        PartesRecusadas(lidas).Should().BeEmpty();
    }

    [Theory(DisplayName = "A forma desconhecida da etapa é recusada no campo do recurso, citando o valor")]
    [InlineData("OUTRA_FORMA")]
    public void Etapa_Desconhecida_RecusaCitandoOValor(string forma)
    {
        EtapasLidas lidas = EtapaComForma(forma);

        lidas.Etapas.Single().Recursos.Should().BeEmpty();
        PartesRecusadas(lidas).Should().Equal(("/etapas/0/recursos/0/formaDeAberturaDoRecurso", CodigoDoErro));
        Mensagens(lidas).Single().Should().Contain($"\"{forma}\"");
    }

    [Fact(DisplayName = "A forma desconhecida da etapa acumula com o prazo recusado, na ordem dos parâmetros")]
    public void Etapa_DesconhecidaEPrazoInvalido_AcumulaNaOrdem()
    {
        EtapasLidas lidas = EtapaComForma("OUTRA_FORMA", Prazo with { PrazoDeInterposicao = new PrazoDeclarado(0m, "DIAS_UTEIS") });

        PartesRecusadas(lidas).Should().Equal(
            ("/etapas/0/recursos/0/prazoValor", "RecursoDaEtapa.PrazoNaoPositivo"),
            ("/etapas/0/recursos/0/formaDeAberturaDoRecurso", CodigoDoErro));
    }
}

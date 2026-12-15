namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class RecusasDasExigenciasDaRetificacaoTests
{
    [Fact]
    public void Ler_ExigenciaNovaComTipoEFaseDesconhecidos_AcumulaRecusasComPosicao()
    {
        ExigenciasLidas lidas = Ler(Exigencia(0, "nova", tipo: "INEXISTENTE", fase: "ausente"));

        Causas(lidas).Should().Contain(c => c.Ponteiro == "/documentosExigidos/exigencias/0/tipoDocumentoCodigo");
        Causas(lidas).Should().Contain(c => c.Ponteiro == "/documentosExigidos/exigencias/0/faseChave");
    }

    [Fact]
    public void Ler_CondicoesVaziasEmExigenciaMantida_RecusaNaPosicao()
    {
        DocumentoExigido gravada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        var gravadas = new Dictionary<string, DocumentoExigido> { ["identidade"] = gravada };
        ExigenciasNoDocumento bloco = new([Exigencia(0, "identidade") with { Condicoes = [] }], []);
        ExigenciasLidas lidas = Ler(bloco, Fases(), [], new(LidoEm), gravadas);
        Causas(lidas).Should().Contain(("/documentosExigidos/exigencias/0/condicoes", "ClausulaDnf.ClausulaVazia"));
    }

    [Fact]
    public void Ler_CondicionalNovaSemCondicao_RecusaNoCampo()
    {
        ExigenciasLidas lidas = Ler(Exigencia(0, "nova") with { Aplicabilidade = Aplicabilidade.Condicional });

        Causas(lidas).Should().Equal(("/documentosExigidos/exigencias/0/condicoes", DocumentoExigido.CondicionalSemCondicao));
    }

    [Fact]
    public void Ler_ExigenciaGravadaAlteradaParaCondicionalSemCondicao_MantemGravadaSemRecusa()
    {
        DocumentoExigido gravada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        var gravadas = new Dictionary<string, DocumentoExigido> { ["identidade"] = gravada };
        ExigenciasNoDocumento bloco = new([Exigencia(0, "identidade") with { Aplicabilidade = Aplicabilidade.Condicional }], []);

        ExigenciasLidas lidas = Ler(bloco, Fases(), [], new(LidoEm), gravadas);

        Causas(lidas).Should().BeEmpty();
        lidas.Exigencias.DocumentosExigidos.Should().ContainSingle().Which.Should().BeSameAs(gravada);
    }

    [Fact]
    public void Ler_TipoGravadoAusenteDoCatalogo_PreservaInstancia()
    {
        DocumentoExigido gravada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        CadastrosCitadosNoDocumento vazios = new(LidoEm);
        var gravadas = new Dictionary<string, DocumentoExigido> { ["identidade"] = gravada };
        ExigenciasNoDocumento bloco = new([Exigencia(0, "identidade")], []);

        ExigenciasLidas lidas = Ler(bloco, Fases(), [], vazios, gravadas);

        lidas.Exigencias.DocumentosExigidos.Should().ContainSingle().Which.Should().BeSameAs(gravada);
    }

    [Fact]
    public void Ler_ExigenciaMantidaComTipoEnviadoDiferente_AdotaInstanciaSemConsultarCatalogo()
    {
        DocumentoExigido gravada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        CadastrosCitadosNoDocumento vazios = new(LidoEm);
        var gravadas = new Dictionary<string, DocumentoExigido> { ["identidade"] = gravada };
        ExigenciasNoDocumento bloco = new([Exigencia(0, "identidade", tipo: "INEXISTENTE")], []);

        ExigenciasLidas lidas = Ler(bloco, Fases(), [], vazios, gravadas);

        lidas.Exigencias.DocumentosExigidos.Should().ContainSingle().Which.Should().BeSameAs(gravada);
        Causas(lidas).Should().BeEmpty();
    }
}

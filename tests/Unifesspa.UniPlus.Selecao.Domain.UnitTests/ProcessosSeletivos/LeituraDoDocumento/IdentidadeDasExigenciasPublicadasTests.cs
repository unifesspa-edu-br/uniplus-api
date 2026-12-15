namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

public sealed class IdentidadeDasExigenciasPublicadasTests
{
    [Fact]
    public void Ler_ExigenciaRetiradaReenviadaCondicionalSemCondicao_RecusaNoCampo()
    {
        DocumentoExigido publicada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        ExigenciaNoDocumento reenviada = Exigencia(0, "identidade") with { Aplicabilidade = Aplicabilidade.Condicional };
        ExigenciasLidas lidas = LerComPublicada(reenviada, publicada);

        Causas(lidas).Should().Equal(("/documentosExigidos/exigencias/0/condicoes", DocumentoExigido.CondicionalSemCondicao));
        lidas.Exigencias.DocumentosExigidos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("identidade", true)]
    [InlineData("outra", false)]
    public void Ler_ChavePublicadaOuNova_ReconheceSomentePelaChave(string chave, bool mesmaChave)
    {
        DocumentoExigido publicada = Ler(Exigencia(0, "identidade")).Exigencias.DocumentosExigidos.Single();
        ExigenciasLidas lidas = LerComPublicada(Exigencia(0, chave), publicada);

        (lidas.Exigencias.DocumentosExigidos.Single().Id == publicada.Id).Should().Be(mesmaChave);
    }

    private static ExigenciasLidas LerComPublicada(ExigenciaNoDocumento exigencia, DocumentoExigido publicada)
    {
        FaseNoDocumento[] fases = Fases();
        FasesLidas fasesLidas = LeituraDasFases.Ler(fases, Cadastros());
        EtapasLidas etapasLidas = LeituraDasEtapas.Ler([], fasesLidas, CadastrosDasEtapas());
        var conhecidas = new ExigenciasConhecidasPelaChave(new Dictionary<string, DocumentoExigido>(),
            new Dictionary<string, Guid> { [publicada.Chave.Valor] = publicada.Id });
        DeclaracoesDoDocumento declaracoes = new(Identificacao(), fases) { Exigencias = new([exigencia], []) };
        return ExigenciasLidas.Ler(declaracoes, CadastrosDasExigencias(), fasesLidas, etapasLidas, conhecidas);
    }
}

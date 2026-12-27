namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class TitulosDosDocumentosRecusadosTests
{
    [Fact]
    public void TituloDoDocumento_MesmaOcorrenciaEmDoisGrupos_UsaOTituloDoGrupoDaExigencia()
    {
        DocumentoRecusadoDaPessoa primeiro = Documento("GRUPO_A");
        DocumentoRecusadoDaPessoa segundo = Documento("GRUPO_B");
        Dictionary<(string Grupo, string OcorrenciaId), string> titulos = new()
        {
            [("GRUPO_A", "pessoa-1")] = "Integrante 1",
            [("GRUPO_B", "pessoa-1")] = "Integrante 2",
        };

        new[] { primeiro, segundo }.Select(documento => IntegrantesDaFamiliaNaChamada.TituloDoDocumento(documento, titulos))
            .Should().Equal("Integrante 1", "Integrante 2");
    }

    private static DocumentoRecusadoDaPessoa Documento(string grupo)
    {
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().Reidratar(Guid.CreateVersion7());
        return new(new DocumentoAReenviarNoRecurso
        {
            ExigenciaId = exigencia.Id,
            ItemDoParecerId = Guid.CreateVersion7(),
            OcorrenciaId = "pessoa-1",
            NomeDoDocumento = "Documento",
            Resultado = ResultadoDoItemDoParecer.NaoAceito,
            MotivoId = null,
            Texto = null,
            ItensDoEdital = [],
            FormatosAceitos = [],
            TamanhoMaximoBytes = 1024,
        }, exigencia, grupo, []);
    }
}

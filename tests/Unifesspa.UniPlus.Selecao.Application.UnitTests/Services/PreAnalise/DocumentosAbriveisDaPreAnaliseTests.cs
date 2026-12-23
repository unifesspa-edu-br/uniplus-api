namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

public sealed class DocumentosAbriveisDaPreAnaliseTests
{
    private static readonly DocumentoExigido Identidade = CenarioDosDocumentosDaInscricaoDeTeste.Exigencia("IDENTIDADE");
    private static readonly string Sha256 = new('a', 64);
    private static readonly string OutroSha256 = new('b', 64);

    [Fact]
    public void De_DocumentoEntregue_RegistraOComprovanteEOConjuntoDosArquivos()
    {
        DocumentoDoCadastro entregue = Documento(Identidade, ocorrenciaId: null, OutroSha256, Sha256);

        DocumentoLidoNaPreAnalise lido = DocumentosAbriveisDaPreAnalise.De([entregue]).Should().ContainSingle().Which;

        (lido.ExigenciaId, lido.OcorrenciaId, lido.ComprovanteId)
            .Should().Be((Identidade.Id, (string?)null, entregue.Comprovante!.Id));
        lido.Arquivos.Should().Be(ArquivosAnalisados.De([Sha256, OutroSha256]));
    }

    [Fact]
    public void De_DocumentoNaoEntregueOuSemAcesso_NaoRegistra()
    {
        DocumentoDoCadastro naoEntregue = Documento(Identidade, "pessoa-1") with { Comprovante = null };
        DocumentoDoCadastro semAcesso = Documento(Identidade, "pessoa-2", Sha256) with { AcessoPermitido = false, Dispensada = true };

        DocumentosAbriveisDaPreAnalise.De([naoEntregue, semAcesso]).Should().BeEmpty();
    }

    [Fact]
    public void De_MesmaExigenciaDeDuasPessoas_RegistraUmPorPessoa()
    {
        IReadOnlyList<DocumentoLidoNaPreAnalise> lidos = DocumentosAbriveisDaPreAnalise.De(
            [Documento(Identidade, "pessoa-1", Sha256), Documento(Identidade, "pessoa-2", Sha256)]);

        lidos.Select(static lido => lido.OcorrenciaId).Should().Equal("pessoa-1", "pessoa-2");
        lidos.Select(static lido => lido.Id).Should().OnlyHaveUniqueItems();
    }

    private static DocumentoDoCadastro Documento(DocumentoExigido exigencia, string? ocorrenciaId, params string[] sha256) =>
        new(exigencia, GrupoCodigo: null, ocorrenciaId, Dispensada: false, AcessoPermitido: true,
            [.. sha256.Select(static (hash, posicao) => new ArquivoDoCadastro(
                Guid.CreateVersion7(), $"Arquivo {posicao + 1}", FormatoPermitido.Pdf, 2048, hash))],
            new ComprovanteDoEnvio(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "HABILITACAO", DateTimeOffset.UnixEpoch, null));
}

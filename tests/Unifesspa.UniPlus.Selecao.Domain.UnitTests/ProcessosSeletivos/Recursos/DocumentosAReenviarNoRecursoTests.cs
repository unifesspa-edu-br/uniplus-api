namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

public sealed class DocumentosAReenviarNoRecursoTests
{
    private const string PessoaDaFamilia = "membro-1";

    private readonly DocumentoExigido _exigencia = DocumentoExigidoTestSupport.Exigencia().Value!;

    [Fact]
    public void Listar_DocumentoNaoAceito_TrazADecisaoDoParecer()
    {
        ItemDoParecerPublicado item = NaoAceito(_exigencia, PessoaDaFamilia);

        IReadOnlyList<DocumentoAReenviarNoRecurso> documentos = DocumentosAReenviarNoRecurso.Listar([_exigencia], [item]);

        documentos.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            ExigenciaId = _exigencia.Id,
            OcorrenciaId = PessoaDaFamilia,
            Resultado = ResultadoDoItemDoParecer.NaoAceito,
            item.Conteudo.MotivoId,
            item.Conteudo.Texto,
            item.Conteudo.ItensDoEdital,
        });
    }

    [Fact]
    public void Listar_DocumentoNaoAceito_TrazONomeOsFormatosEOTamanhoDaExigencia()
    {
        IReadOnlyList<DocumentoAReenviarNoRecurso> documentos = DocumentosAReenviarNoRecurso.Listar([_exigencia], [NaoAceito(_exigencia)]);

        documentos.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            NomeDoDocumento = "Laudo médico",
            FormatosAceitos = new[] { FormatoPermitido.Pdf, FormatoPermitido.Jpeg, FormatoPermitido.Png },
            TamanhoMaximoBytes = ArquivoDaApresentacao.LimiteAnunciadoDe(_exigencia),
        });
    }

    [Fact]
    public void Listar_ExigenciaComLimiteProprio_AnunciaOLimiteDaExigencia()
    {
        DocumentoExigido exigencia = DocumentoExigidoTestSupport.Exigencia(tamanhoMaximoBytes: 2048).Value!;

        IReadOnlyList<DocumentoAReenviarNoRecurso> documentos = DocumentosAReenviarNoRecurso.Listar([exigencia], [NaoAceito(exigencia)]);

        documentos.Should().ContainSingle().Which.TamanhoMaximoBytes.Should().Be(2048);
    }

    [Fact]
    public void Listar_DocumentoAceito_NaoEntra()
    {
        DocumentoExigido outra = DocumentoExigidoTestSupport.Exigencia().Value!;

        IReadOnlyList<DocumentoAReenviarNoRecurso> documentos =
            DocumentosAReenviarNoRecurso.Listar([_exigencia, outra], [Aceito(_exigencia), NaoAceito(outra)]);

        documentos.Should().ContainSingle().Which.ExigenciaId.Should().Be(outra.Id);
    }

    [Fact]
    public void Listar_MesmaExigenciaDeDuasPessoas_TrazUmDocumentoPorPessoaNaOrdemDoParecer()
    {
        IReadOnlyList<DocumentoAReenviarNoRecurso> documentos = DocumentosAReenviarNoRecurso.Listar(
            [_exigencia], [NaoAceito(_exigencia, "membro-2"), NaoAceito(_exigencia), NaoAceito(_exigencia, PessoaDaFamilia)]);

        documentos.Select(documento => documento.OcorrenciaId).Should().Equal("membro-2", null, PessoaDaFamilia);
    }

    [Fact]
    public void Listar_DocumentoObrigatorioNaoApresentado_PodeSerEnviado()
    {
        ItemDoParecerPublicado item = NaoAceito(_exigencia, arquivos: ArquivosAnalisados.De([]));

        DocumentosAReenviarNoRecurso.Listar([_exigencia], [item]).Should().ContainSingle();
    }

    [Fact]
    public void Listar_SemParecerPorDocumento_DevolveListaVazia() =>
        DocumentosAReenviarNoRecurso.Listar([_exigencia], []).Should().BeEmpty();

    [Fact]
    public void Listar_DocumentoNaoAceitoDeExigenciaForaDaVersao_Interrompe()
    {
        DocumentoExigido foraDaVersao = DocumentoExigidoTestSupport.Exigencia().Value!;

        Action listar = () => DocumentosAReenviarNoRecurso.Listar([_exigencia], [NaoAceito(foraDaVersao)]);

        listar.Should().Throw<InvalidOperationException>().WithMessage($"*{foraDaVersao.Id}*");
    }

    [Fact]
    public void ToString_NaoMostraOConteudoDoParecer()
    {
        IReadOnlyList<DocumentoAReenviarNoRecurso> documentos =
            DocumentosAReenviarNoRecurso.Listar([_exigencia], [NaoAceito(_exigencia, PessoaDaFamilia)]);

        documentos.Should().ContainSingle().Which.ToString().Should().Be(nameof(DocumentoAReenviarNoRecurso));
    }

    private static ItemDoParecerPublicado NaoAceito(
        DocumentoExigido exigencia, string? ocorrenciaId = null, ArquivosAnalisados? arquivos = null) =>
        new(exigencia.Id, ocorrenciaId, new(Guid.CreateVersion7(), ResultadoDoItemDoParecer.NaoAceito, Guid.CreateVersion7(),
            ["9.14"], "Falta a assinatura.", arquivos ?? ArquivosAnalisados.De([new string('a', 64)]))
        { DataDeEmissao = null, DataDeVencimento = null });

    private static ItemDoParecerPublicado Aceito(DocumentoExigido exigencia) =>
        new(exigencia.Id, null, new(Guid.CreateVersion7(), ResultadoDoItemDoParecer.Aceito, null, [], null,
            ArquivosAnalisados.De([new string('a', 64)]))
        { DataDeEmissao = null, DataDeVencimento = null });
}

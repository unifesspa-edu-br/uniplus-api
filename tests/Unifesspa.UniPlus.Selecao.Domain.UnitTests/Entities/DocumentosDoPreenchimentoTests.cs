namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DocumentosDoPreenchimentoTests
{
    private static readonly DateTimeOffset Fim = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _preenchimento = Guid.NewGuid();
    private readonly DocumentoExigido _exigencia = new DocumentoExigidoBuilder().Construir();

    private ApresentacaoDeDocumento Documento(Guid preenchimento, string? grupo = null, string? membro = null) =>
        ApresentacaoDeDocumento.Criar(Guid.NewGuid(), preenchimento, _exigencia, grupo, membro).Value!;

    private ArquivoDaApresentacao Arquivo(ApresentacaoDeDocumento documento, char hash, bool verificado = true)
    {
        RelogioFixo relogio = new(Fim.AddDays(-1));
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(documento.Id), documento.InscricaoId, _exigencia, "application/pdf", 100, relogio, TimeSpan.FromHours(1)).Value!;
        arquivo.Confirmar("etag", relogio);
        if (verificado)
        {
            arquivo.RegistrarVerificado(100, new string(hash, 64), FormatoPermitido.Pdf);
        }
        return arquivo;
    }

    private static DocumentoDoComprovante Item(ApresentacaoDeDocumento documento, params char[] hashes) =>
        new(documento.ExigenciaId, documento.TipoDocumentoCodigo, documento.NomeDoDocumento, true, "SATISFEITA",
            documento.MembroId, null, [.. hashes.Select(h => new ArquivoDoComprovante(new string(h, 64), 100, "PDF"))]);

    private void Encerrar(ApresentacaoDeDocumento[] documentos, ArquivoDaApresentacao[] arquivos, DocumentoDoComprovante[] comprovante) =>
        new DocumentosDoPreenchimento(_preenchimento, documentos, arquivos, comprovante).EncerrarPrazo(Fim);

    [Fact]
    public void EncerrarPrazo_HashForaDoComprovante_NaoApresenta()
    {
        ApresentacaoDeDocumento documento = Documento(_preenchimento);
        ArquivoDaApresentacao verificado = Arquivo(documento, 'a');
        ArquivoDaApresentacao pendente = Arquivo(documento, 'b', false);
        Encerrar([documento], [verificado, pendente], [Item(documento, 'c')]);
        verificado.ApresentadoEm.Should().BeNull();
        pendente.ApresentadoEm.Should().BeNull();
        pendente.ApresentacaoId.Should().Be(documento.Id);
        pendente.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
    }

    [Fact]
    public void EncerrarPrazo_DoisArquivosDoMesmoDocumento_ApresentaSomenteOQueConstaNoComprovante()
    {
        ApresentacaoDeDocumento documento = Documento(_preenchimento);
        ArquivoDaApresentacao incluido = Arquivo(documento, 'a');
        ArquivoDaApresentacao ausente = Arquivo(documento, 'b');
        Encerrar([documento], [incluido, ausente], [Item(documento, 'a')]);
        incluido.ApresentadoEm.Should().Be(Fim);
        ausente.ApresentadoEm.Should().BeNull();
    }

    [Fact]
    public void EncerrarPrazo_DocumentoAusenteDoComprovante_MantemArquivosIntactos()
    {
        ApresentacaoDeDocumento documento = Documento(_preenchimento, "FAMILIA", "pessoa-1");
        ArquivoDaApresentacao arquivo = Arquivo(documento, 'a');
        ArquivoDaApresentacao apresentado = Arquivo(documento, 'b');
        apresentado.ApresentarNoFimDoPrazo(Fim.AddDays(-1));
        Encerrar([documento], [arquivo, apresentado], []);
        arquivo.ApresentadoEm.Should().BeNull();
        apresentado.ApresentadoEm.Should().Be(Fim.AddDays(-1));
        arquivo.ApresentacaoId.Should().Be(documento.Id);
        apresentado.ApresentacaoId.Should().Be(documento.Id);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        apresentado.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
    }

    [Fact]
    public void EncerrarPrazo_EmVerificacaoSemDocumentoNoComprovante_PreservaArquivo()
    {
        ApresentacaoDeDocumento documento = Documento(_preenchimento);
        ArquivoDaApresentacao arquivo = Arquivo(documento, 'a', false);
        Encerrar([documento], [arquivo], []);
        arquivo.ApresentadoEm.Should().BeNull();
        arquivo.ApresentacaoId.Should().Be(documento.Id);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
    }

    [Fact]
    public void EncerrarPrazo_MesmaExigenciaOutraPessoa_NaoApresenta()
    {
        ApresentacaoDeDocumento documento = Documento(_preenchimento, "FAMILIA", "pessoa-1");
        ApresentacaoDeDocumento outraPessoa = Documento(_preenchimento, "FAMILIA", "pessoa-2");
        ArquivoDaApresentacao arquivo = Arquivo(documento, 'a');
        Encerrar([documento], [arquivo], [Item(outraPessoa, 'a')]);
        arquivo.ApresentadoEm.Should().BeNull();
        arquivo.ApresentacaoId.Should().Be(documento.Id);
    }

    [Fact]
    public void EncerrarPrazo_JaApresentado_PreservaInstanteAoRepetir()
    {
        ApresentacaoDeDocumento documento = Documento(_preenchimento);
        ArquivoDaApresentacao arquivo = Arquivo(documento, 'a');
        arquivo.ApresentarNoFimDoPrazo(Fim.AddDays(-1));
        Encerrar([documento], [arquivo], [Item(documento, 'a')]);
        Encerrar([documento], [arquivo], [Item(documento, 'a')]);
        arquivo.ApresentadoEm.Should().Be(Fim.AddDays(-1));
    }

    [Fact]
    public void EncerrarPrazo_OutroPreenchimento_NaoTocaDocumento()
    {
        ApresentacaoDeDocumento documento = Documento(Guid.NewGuid());
        ArquivoDaApresentacao arquivo = Arquivo(documento, 'a');
        Encerrar([documento], [arquivo], [Item(documento, 'a')]);
        arquivo.ApresentadoEm.Should().BeNull();
        arquivo.ApresentacaoId.Should().Be(documento.Id);
    }
}

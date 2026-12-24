namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ArquivosDosComprovantesTests
{
    private const string Pessoa = "pessoa-1";
    private readonly DocumentoExigido _exigencia = new DocumentoExigidoBuilder().Construir();

    [Theory]
    [InlineData(Pessoa, 'a', true)]
    [InlineData(Pessoa, 'b', true)]
    [InlineData(Pessoa, 'c', false)]
    [InlineData("pessoa-2", 'a', false)]
    [InlineData(null, 'a', false)]
    public void Contem_ArquivoDeAlgumDosComprovantes_ComparaPessoaEConteudo(string? membro, char hash, bool esperado)
    {
        ArquivosDosComprovantes arquivos = new([Item(_exigencia.Id, 'a'), Item(_exigencia.Id, 'b')]);
        ApresentacaoDeDocumento documento = Documento(membro);

        arquivos.Contem(documento, Arquivo(documento, hash)).Should().Be(esperado);
    }

    [Fact]
    public void Contem_MesmoConteudoEmOutraExigencia_NaoConsta()
    {
        ArquivosDosComprovantes arquivos = new([Item(Guid.CreateVersion7(), 'a')]);
        ApresentacaoDeDocumento documento = Documento(Pessoa);

        arquivos.Contem(documento, Arquivo(documento, 'a')).Should().BeFalse();
    }

    [Fact]
    public void Contem_ArquivoAindaSemHash_NaoConsta()
    {
        ArquivosDosComprovantes arquivos = new([Item(_exigencia.Id, 'a')]);
        ApresentacaoDeDocumento documento = Documento(Pessoa);

        arquivos.Contem(documento, Arquivo(documento, null)).Should().BeFalse();
    }

    private static DocumentoDoComprovante Item(Guid exigenciaId, char hash) =>
        new(exigenciaId, "RG", "Documento de identidade", true, "SATISFEITA", Pessoa, null, [new(new string(hash, 64), 100, "PDF")]);

    private ApresentacaoDeDocumento Documento(string? membro) =>
        ApresentacaoDeDocumento.Criar(Guid.NewGuid(), Guid.NewGuid(), _exigencia, membro is null ? null : "FAMILIA", membro).Value!;

    private ArquivoDaApresentacao Arquivo(ApresentacaoDeDocumento documento, char? hash)
    {
        RelogioFixo relogio = new(new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(documento.Id), documento.InscricaoId, _exigencia, "application/pdf", 100, relogio, TimeSpan.FromHours(1)).Value!;
        arquivo.Confirmar("etag", relogio);
        if (hash is { } letra)
        {
            arquivo.RegistrarVerificado(100, new string(letra, 64), FormatoPermitido.Pdf);
        }

        return arquivo;
    }
}

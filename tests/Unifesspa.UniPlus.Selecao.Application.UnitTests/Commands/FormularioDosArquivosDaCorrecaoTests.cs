namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormularioDosArquivosDaCorrecaoTests
{
    [Fact]
    public void FormularioDe_ArquivosDeCorrecoesDiferentes_IdentificaCadaFormulario()
    {
        (ArquivosDaInscricao arquivos, ArquivoDaApresentacao arquivo1, ArquivoDaApresentacao arquivo2) = PrepararArquivos();
        arquivos.FormularioDe(arquivo1).Should().Be("PRIMEIRO");
        arquivos.FormularioDe(arquivo2).Should().Be("SEGUNDO");
    }

    private static (ArquivosDaInscricao, ArquivoDaApresentacao, ArquivoDaApresentacao) PrepararArquivos()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.ComFormularioEnviado();
        Guid primeiro = Guid.NewGuid();
        Guid segundo = Guid.NewGuid();
        CorrecoesDaInscricao correcoes = CriarCorrecoes(inscricao, primeiro, segundo);
        ApresentacaoDaCorrecaoPendente apresentacao1 = Apresentacao(correcoes, primeiro, cenario.Laudo);
        ApresentacaoDaCorrecaoPendente apresentacao2 = Apresentacao(correcoes, segundo, cenario.Laudo);
        ArquivoDaApresentacao arquivo1 = Arquivo(inscricao, cenario, apresentacao1);
        ArquivoDaApresentacao arquivo2 = Arquivo(inscricao, cenario, apresentacao2);
        Dictionary<Guid, IDocumentoDaInscricao> apresentacoes = new() { [apresentacao1.Id] = apresentacao1, [apresentacao2.Id] = apresentacao2 };
        ArquivosDaInscricao arquivos = ArquivosDaInscricao.Criar(apresentacoes, [arquivo1, arquivo2], correcoes,
            new Dictionary<Guid, string> { [primeiro] = "PRIMEIRO", [segundo] = "SEGUNDO" }, null);

        return (arquivos, arquivo1, arquivo2);
    }

    private static ApresentacaoDaCorrecaoPendente Apresentacao(CorrecoesDaInscricao correcoes, Guid preenchimento, DocumentoExigido exigencia) =>
        ApresentacaoDaCorrecaoPendente.Criar(correcoes.Todas.Single(c => c.PreenchimentoId == preenchimento).Id, exigencia, null);

    private static CorrecoesDaInscricao CriarCorrecoes(Inscricao inscricao, Guid primeiro, Guid segundo)
    {
        CorrecoesDaInscricao correcoes = new(inscricao.Id, new Dictionary<string, Guid> { ["PRIMEIRO"] = primeiro, ["SEGUNDO"] = segundo }, []);
        correcoes.DoFormulario("PRIMEIRO", inscricao.Formulario);
        correcoes.DoFormulario("SEGUNDO", inscricao.Formulario);
        return correcoes;
    }

    private static ArquivoDaApresentacao Arquivo(Inscricao inscricao, CenarioDosDocumentosDaInscricaoDeTeste cenario, ApresentacaoDaCorrecaoPendente apresentacao) =>
        ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(apresentacao.Id), inscricao.Id,
            cenario.Laudo, "application/pdf", 1024, DivulgacaoDeTeste.Relogio, TimeSpan.FromMinutes(15)).Value!;
}

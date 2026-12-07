namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AnexosDoEdital;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListaDeAnexosDoEditalTests
{
    [Fact]
    public void DefinirOrdemENomes_ItemNulo_RecusaDocumentoNaoEncontradoNaPosicao()
    {
        Result resultado = new ListaDeAnexosDoEdital([]).DefinirOrdemENomes([null!]);
        resultado.Errors.Select(e => (e.Field, e.Error)).Should().Equal(
            ("anexos[0].documentoId", AnexoDoEdital.DocumentoNaoEncontrado),
            ("anexos[0].nome", AnexoDoEdital.RecusaDoNome(null, null)!));
    }

    [Fact(DisplayName = "Nomes inválidos são recusados após os documentos ausentes ou não encontrados")]
    public void DefinirOrdemENomes_DocumentosAusentesENomesInvalidos_AcumulaRecusas()
    {
        Result resultado = new ListaDeAnexosDoEdital([]).DefinirOrdemENomes([new(null, ""), new(Guid.NewGuid(), "a/b")]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[0].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido));
    }

    [Fact(DisplayName = "Sem documento o limite e o Unicode do nome ainda são conferidos")]
    public void DefinirOrdemENomes_SemDocumentos_ConfereLimiteEUnicode()
    {
        Result resultado = new ListaDeAnexosDoEdital([]).DefinirOrdemENomes(
            [new(null, new string('a', 121)), new(null, "\uD800"), new(null, new string('a', 120))]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[0].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[2].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado));
    }

    [Fact]
    public void DefinirOrdemENomes_PedidoValido_GravaOrdemENomes()
    {
        DocumentoAPublicar primeiro = Criar(Guid.NewGuid());
        DocumentoAPublicar segundo = Criar(primeiro.ProcessoSeletivoId);
        Result resultado = new ListaDeAnexosDoEdital([primeiro, segundo]).DefinirOrdemENomes(
            [new(segundo.Id, " Segundo "), new(primeiro.Id, "Primeiro")]);
        resultado.IsSuccess.Should().BeTrue();
        segundo.ApresentacaoNoEdital.Should().Be(new ApresentacaoNoEdital(1, "Segundo.pdf"));
        primeiro.ApresentacaoNoEdital.Should().Be(new ApresentacaoNoEdital(2, "Primeiro.pdf"));
    }

    [Fact]
    public void DefinirOrdemENomes_AnexoFaltante_RecusaListaIncompleta()
    {
        DocumentoAPublicar documento = Criar(Guid.NewGuid());
        Result resultado = new ListaDeAnexosDoEdital([documento]).DefinirOrdemENomes([]);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AnexoDoEditalErrorCodes.ListaIncompleta);
        documento.ApresentacaoNoEdital.Should().BeNull();
    }

    [Fact]
    public void DefinirOrdemENomes_DocumentoDeOutroProcesso_RecusaComoNaoEncontrado()
    {
        DocumentoAPublicar documento = Criar(Guid.NewGuid());
        DocumentoAPublicar outro = Criar(Guid.NewGuid());
        Result resultado = new ListaDeAnexosDoEdital([documento]).DefinirOrdemENomes([new(documento.Id, "Nome"), new(outro.Id, "Outro")]);
        resultado.Errors.Should().ContainSingle().Which.Error.Should().Be(AnexoDoEdital.DocumentoNaoEncontrado);
        documento.ApresentacaoNoEdital.Should().BeNull();
    }

    [Fact]
    public void DefinirOrdemENomes_NomeInvalido_RecusaNome()
    {
        DocumentoAPublicar documento = Criar(Guid.NewGuid());
        Result resultado = new ListaDeAnexosDoEdital([documento]).DefinirOrdemENomes([new(documento.Id, "nome/invalido")]);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AnexoDoEditalErrorCodes.NomeInvalido);
        documento.ApresentacaoNoEdital.Should().BeNull();
    }

    [Fact]
    public void DefinirOrdemENomes_DocumentoRepetido_RecusaRepeticao()
    {
        DocumentoAPublicar documento = Criar(Guid.NewGuid());
        Result resultado = new ListaDeAnexosDoEdital([documento]).DefinirOrdemENomes([new(documento.Id, "Nome"), new(documento.Id, "Nome")]);
        resultado.Errors.Should().ContainSingle().Which.Error.Should().Be(AnexoDoEdital.DocumentoRepetido);
        documento.ApresentacaoNoEdital.Should().BeNull();
    }

    [Fact]
    public void DefinirOrdemENomes_TodasAsRecusas_SaemPorPosicaoDepoisRepeticaoEListaIncompleta()
    {
        DocumentoAPublicar primeiro = Criar(Guid.NewGuid());
        DocumentoAPublicar faltante = Criar(primeiro.ProcessoSeletivoId);
        Result resultado = new ListaDeAnexosDoEdital([primeiro, faltante]).DefinirOrdemENomes(
            [new(Guid.NewGuid(), "Outro"), new(primeiro.Id, "ruim/um"), new(primeiro.Id, "ruim/dois"), new(Guid.NewGuid(), "Outro")]);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[2].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[3].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[2].documentoId", AnexoDoEditalErrorCodes.Repetido),
            ("anexos", AnexoDoEditalErrorCodes.ListaIncompleta));
        primeiro.ApresentacaoNoEdital.Should().BeNull();
    }

    private static DocumentoAPublicar Criar(Guid processo) => DocumentoAPublicar.IniciarPendente(
        processo, FinalidadeDoDocumento.AnexoDoEdital, "arquivo", TiposDeMidiaDeArquivo.Pdf, new FakeTimeProvider(), TimeSpan.FromMinutes(15)).Value!;
}

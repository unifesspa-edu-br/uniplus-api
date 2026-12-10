namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AnexosDoEdital;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.AnexosDoEdital.ListaDeAnexosDoEditalTests;

public sealed class RecusasDaListaDeAnexosDoEditalTests
{
    [Fact]
    public void Reunir_DocumentoRepetidoComNomeInvalido_AcumulaRecusasPorPosicao()
    {
        Guid documento = Guid.NewGuid();
        AnexoSolicitadoDoEdital[] pedidos = [new(Guid.NewGuid(), "Nome"), new(documento, "Nome"), new(documento, "inválido")];
        DomainError nomeInvalido = new(AnexoDoEditalErrorCodes.NomeInvalido, "Nome inválido.");

        IReadOnlyList<FieldError> recusas = RecusasDaListaDeAnexosDoEdital.Reunir(pedidos, [],
            (_, posicao) => posicao == 2 ? [new FieldError("anexos[2].nome", nomeInvalido)] : []);

        recusas.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[2].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[2].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }

    [Theory]
    [InlineData(AnexoDoEditalErrorCodes.NaoEncontrado)]
    [InlineData(AnexoDoEditalErrorCodes.FinalidadeIncompativel)]
    public void Reunir_DocumentoRecusadoERepetido_AcumulaAsRecusas(string codigo)
    {
        Guid documento = Guid.NewGuid();
        AnexoSolicitadoDoEdital[] pedidos = [new(documento, "Primeiro"), new(documento, "Segundo"), new(documento, "Terceiro")];
        DomainError erro = new(codigo, "Documento recusado.");

        IReadOnlyList<FieldError> recusas = RecusasDaListaDeAnexosDoEdital.Reunir(pedidos, [],
            (_, posicao) => [new FieldError($"anexos[{posicao}].documentoId", erro)]);

        recusas.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].documentoId", codigo), ("anexos[1].documentoId", codigo), ("anexos[2].documentoId", codigo),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido),
            ("anexos[2].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }

    [Theory]
    [InlineData("quadro", "quadro.pdf")]
    [InlineData(" quadro ", "quadro.pdf ")]
    public void Reunir_NomesEquivalentes_RecusaOSegundo(string primeiro, string segundo)
    {
        DocumentoAPublicar a = Criar(Guid.NewGuid(), TiposDeMidiaDeArquivo.Pdf);
        DocumentoAPublicar b = Criar(Guid.NewGuid(), TiposDeMidiaDeArquivo.Pdf);
        IReadOnlyList<FieldError> recusas = RecusasDaListaDeAnexosDoEdital.Reunir(
            [new(a.Id, primeiro), new(b.Id, segundo)], [a, b], (_, _) => []);
        recusas.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[1].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido));
    }

    [Fact]
    public void Reunir_ExtensoesDiferentesENaoEncontrado_NaoRepeteNome()
    {
        DocumentoAPublicar a = Criar(Guid.NewGuid(), TiposDeMidiaDeArquivo.Pdf);
        DocumentoAPublicar b = Criar(Guid.NewGuid(), TiposDeMidiaDeArquivo.Docx);
        IReadOnlyList<FieldError> recusas = RecusasDaListaDeAnexosDoEdital.Reunir(
            [new(Guid.NewGuid(), "a.pdf"), new(a.Id, "a"), new(b.Id, "a")], [a, b], (_, _) => []);
        recusas.Should().BeEmpty();
    }

}

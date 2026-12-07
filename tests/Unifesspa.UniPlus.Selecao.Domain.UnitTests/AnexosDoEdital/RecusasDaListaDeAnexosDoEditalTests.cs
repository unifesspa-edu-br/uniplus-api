namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AnexosDoEdital;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecusasDaListaDeAnexosDoEditalTests
{
    [Fact]
    public void Reunir_DocumentoRepetidoComNomeInvalido_AcumulaRecusasPorPosicao()
    {
        Guid documento = Guid.NewGuid();
        AnexoSolicitadoDoEdital[] pedidos = [new(Guid.NewGuid(), "Nome"), new(documento, "Nome"), new(documento, "inválido")];
        DomainError nomeInvalido = new(AnexoDoEditalErrorCodes.NomeInvalido, "Nome inválido.");

        IReadOnlyList<FieldError> recusas = RecusasDaListaDeAnexosDoEdital.Reunir(pedidos,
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

        IReadOnlyList<FieldError> recusas = RecusasDaListaDeAnexosDoEdital.Reunir(pedidos,
            (_, posicao) => [new FieldError($"anexos[{posicao}].documentoId", erro)]);

        recusas.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].documentoId", codigo), ("anexos[1].documentoId", codigo), ("anexos[2].documentoId", codigo),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido),
            ("anexos[2].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }
}

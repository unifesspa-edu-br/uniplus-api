namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ListaDeConvocadosTests
{
    [Fact]
    public void Criar_ListaValida_GuardaNaOrdemInformada()
    {
        ConvocadoInformado[] informados = [Convocado("2", 2), Convocado("1", 1)];

        ListaDeConvocados lista = ListaDeConvocados.Criar(informados).Value!;

        lista.Convocados.Should().Equal(informados);
    }

    [Fact]
    public void Criar_ListaVazia_Recusa()
    {
        Result<ListaDeConvocados> lista = ListaDeConvocados.Criar([]);

        lista.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ChamadaErrorCodes.ListaVazia);
    }

    [Fact(DisplayName = "Soma as repetições, da segunda ocorrência em diante, e depois as posições inválidas")]
    public void Criar_RepeticoesEPosicoesInvalidas_SomaNaOrdem()
    {
        Result<ListaDeConvocados> lista = ListaDeConvocados.Criar(
            [Convocado("1", 0), Convocado("2", 2), Convocado("1", 3), Convocado("1", -1)]);

        lista.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("convocados[2].numeroInscricao", ConvocacaoErrorCodes.InscricaoRepetida),
            ("convocados[3].numeroInscricao", ConvocacaoErrorCodes.InscricaoRepetida),
            ("convocados[0].posicao", ConvocacaoErrorCodes.PosicaoInvalida),
            ("convocados[3].posicao", ConvocacaoErrorCodes.PosicaoInvalida));
    }

    [Fact]
    public void Criar_SemNumeroDeInscricao_NaoContaComoRepeticao()
    {
        Result<ListaDeConvocados> lista = ListaDeConvocados.Criar([Convocado(null, 1), Convocado(null, 2)]);

        lista.IsSuccess.Should().BeTrue();
    }

    private static ConvocadoInformado Convocado(string? numero, int posicao) => new(numero, Guid.NewGuid(), "GERAL", posicao);
}

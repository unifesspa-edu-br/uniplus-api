namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

public sealed class CodigoDoFormularioDoRecursoTests
{
    [Fact]
    public void Conversor_CodigoDeSessentaCaracteres_RestauraCodigo()
    {
        string codigo = new('A', 60);
        CodigoDoFormularioValueConverter conversor = new();
        object? gravado = conversor.ConvertToProvider(CodigoDoFormulario.Criar(codigo).Value!);
        CodigoDoFormulario lido = (CodigoDoFormulario)conversor.ConvertFromProvider(gravado)!;

        gravado.Should().Be(codigo);
        lido.Valor.Should().Be(codigo);
    }
}

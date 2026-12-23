namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Desligada, a consulta cobra de quem chama o mesmo que cobraria ligada.</summary>
public sealed class ConsultaDoVinculoDesligadaTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(IConsultaDoVinculoAtivo.MaximoDeCpfs + 1)]
    public async Task Consultar_QuantidadeForaDoLimite_EErroDeQuemChama(int quantidade)
    {
        using CenarioDaApiAcademica cenario = Desligado();
        Cpf[] cpfs = [.. Enumerable.Repeat(PersonasDeTeste.FernandaDrumond, quantidade)];

        Func<Task> consultar = () => cenario.ConsultarAsync(cpfs);

        await consultar.Should().ThrowAsync<ArgumentException>().WithParameterName("cpfs");
    }

    [Fact]
    public async Task Consultar_CancelamentoJaPedido_PropagaOCancelamento()
    {
        using CenarioDaApiAcademica cenario = Desligado();

        Func<Task> consultar = () => cenario.ConsultarUmaPessoaAsync(new CancellationToken(canceled: true));

        await consultar.Should().ThrowAsync<OperationCanceledException>();
    }

    private static CenarioDaApiAcademica Desligado() => new(_ => CenarioDaApiAcademica.NinguemComVinculo(), opcoes: []);
}

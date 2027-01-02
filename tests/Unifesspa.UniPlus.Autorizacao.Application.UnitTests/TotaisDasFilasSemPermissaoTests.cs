namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Providencias;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Os totais das filas só perguntam o que a pessoa pode ver: a permissão que falta não é uma tentativa.</summary>
public sealed class TotaisDasFilasSemPermissaoTests
{
    [Fact(DisplayName = "Sem permissão, os totais saem nulos, sem contar no banco e sem gravar recusa")]
    public async Task Obter_SemPermissao_NaoContaNemGravaRecusa()
    {
        IProvidenciaRepository providencias = Substitute.For<IProvidenciaRepository>();
        IPedidoDeConcessaoRepository pedidos = Substitute.For<IPedidoDeConcessaoRepository>();
        VerificadorDeTeste verificador = new("cecilia.moura", []);
        LeituraDaProvidencia leitura = new(providencias, new CenarioDaGovernancaDaVersao.RelogioFixo(ProvidenciaBuilder.Agora));

        Result<TotaisDasFilasDeAcessoDto> totais = await ObterTotaisDasFilasDeAcessoQueryHandler.Handle(
            new(), leitura, pedidos, verificador, Usuarios.De(ProvidenciaBuilder.Cecilia), CancellationToken.None);

        totais.Value.Should().Be(new TotaisDasFilasDeAcessoDto(null, null, null));
        providencias.ReceivedCalls().Should().BeEmpty();
        pedidos.ReceivedCalls().Should().BeEmpty();
        verificador.Gravados.Should().BeEmpty();
    }
}

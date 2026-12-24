namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

public sealed class AcessoAIdentificadoresDoConflitoTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.Permitido, true)]
    [InlineData(ResultadoDoAcesso.Negado, false)]
    public async Task PodeConsultar_NoContextoDaBanca_UsaPermissaoDeIdentificadores(ResultadoDoAcesso acesso, bool esperado)
    {
        EtapaProcesso etapa = EtapaDaNota("NOTA");
        FaseCronograma fase = FaseSemHomologacao("NOTA", BancaDeImportacao("importacao"));
        EscopoDeNotasDoEnem escopo = new(Guid.NewGuid(), etapa.Id, "2025", Guid.NewGuid(), Configuracao([fase], etapa), null, 1);
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoPermitida(null!, null!, null!));
        verificador.AvaliarAsync(PermissaoSelecao.DadosIdentificadoresConsultar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(acesso == ResultadoDoAcesso.Permitido
                ? new DecisaoPermitida(null!, null!, null!) : new DecisaoNegada(null!, null!, null!));
        Result<AcessoAosInscritosDoInep> resultado = await new AcessoAosIdentificadoresDoInscritoPeloInep(verificador, new AcessoAsInscricoesExibidas(verificador))
            .DecidirConsultaAsync(escopo, CancellationToken.None);
        resultado.Value!.VeIdentificadores.Should().Be(esperado);
        await verificador.Received(1).AvaliarAsync(PermissaoSelecao.DadosIdentificadoresConsultar.Requisito,
            Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }
}

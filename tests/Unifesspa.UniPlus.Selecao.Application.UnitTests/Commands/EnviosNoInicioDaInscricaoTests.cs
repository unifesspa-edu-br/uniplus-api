namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static IniciarInscricaoCommandHandlerTests;

public sealed class EnviosNoInicioDaInscricaoTests
{
    [Fact]
    public async Task Iniciar_InscricaoExistente_DevolveEnvios()
    {
        (Cenario cenario, Inscricao inscricao) = ComInscricaoAtiva(PersonasDeTeste.FernandaDrumond);
        FluxoDaInscricaoDeTeste fluxo = Fluxo(cenario);
        EnvioDeFormulario envio = new("DADOS", "INSCRICAO", Guid.CreateVersion7(), DentroDoPeriodo);
        fluxo.Envios.PorInscricaoAsync(ProcessoId, inscricao.Id, Arg.Any<CancellationToken>()).Returns([envio]);
        Result<InscricaoDto> resultado = await fluxo.IniciarAsync(new IniciarInscricaoCommand(ProcessoId), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.FormulariosEnviados.Should().Equal(envio);
        await fluxo.Envios.Received(1).PorInscricaoAsync(ProcessoId, inscricao.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Iniciar_InscricaoNova_DevolveListaVazia()
    {
        FluxoDaInscricaoDeTeste fluxo = Fluxo(MontarCriacao(PersonasDeTeste.FernandaDrumond));
        Result<InscricaoDto> resultado = await fluxo.IniciarAsync(new IniciarInscricaoCommand(ProcessoId), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.FormulariosEnviados.Should().BeEmpty();
    }

    [Fact]
    public async Task Iniciar_FalhaNaConsultaDeEnvios_PropagaExcecao()
    {
        (Cenario cenario, Inscricao inscricao) = ComInscricaoAtiva(PersonasDeTeste.FernandaDrumond);
        FluxoDaInscricaoDeTeste fluxo = Fluxo(cenario);
        fluxo.Envios.PorInscricaoAsync(ProcessoId, inscricao.Id, Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<EnvioDeFormulario>>>(_ => throw new InvalidOperationException("Falha na leitura"));
        Func<Task> iniciar = async () => await fluxo.IniciarAsync(new IniciarInscricaoCommand(ProcessoId), CancellationToken.None);
        await iniciar.Should().ThrowAsync<InvalidOperationException>();
    }

    private static FluxoDaInscricaoDeTeste Fluxo(Cenario cenario)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        usuario.UserId.Returns("conta-1");
        usuario.Issuer.Returns("https://issuer");
        return new FluxoDaInscricaoDeTeste
        {
            Inscricoes = cenario.Inscricoes,
            Consultas = cenario.Consultas,
            Certames = cenario.Divulgados,
            Processos = cenario.Processos,
            Codecs = cenario.Codecs,
            Usuario = usuario,
        };
    }
}

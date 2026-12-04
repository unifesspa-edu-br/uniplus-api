namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Providencias;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AceitePendenteNaProvidenciaTests
{
    [Fact]
    public async Task Obter_AceitePendente_DevolveErroCompartilhado()
    {
        ProvidenciaComConcessao item = CriarItem();
        IProvidenciaRepository repositorio = Substitute.For<IProvidenciaRepository>();
        repositorio.ObterComConcessaoAsync(item.Id, default).Returns(item);
        LeituraDaProvidencia leitura = new(repositorio, new CenarioDaGovernancaDaVersao.RelogioFixo(ProvidenciaBuilder.Agora));

        Result<ProvidenciaDto> resultado = await leitura.ObterAsync(item.Id, Verificador(), null, CancellationToken.None);

        resultado.Error!.Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, ProvidenciaErrorCodes.NaoEncontrada)]
    public async Task Obter_ProvidenciaInexistente_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.ArgAt<PermissionRequirement>(0))));
        LeituraDaProvidencia leitura = new(Substitute.For<IProvidenciaRepository>(), new CenarioDaGovernancaDaVersao.RelogioFixo(ProvidenciaBuilder.Agora));
        Result<ProvidenciaDto> resposta = await leitura.ObterAsync(Guid.Empty, verificador, null, CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    [Fact]
    public async Task Liberar_AceitePendente_OmiteProvidencia()
    {
        IReadOnlyList<ProvidenciaComConcessao> resultado = await AcessoAProvidencia.LiberarAsync(Verificador(), [CriarItem()], CancellationToken.None);

        resultado.Should().BeEmpty();
    }

    private static ProvidenciaComConcessao CriarItem()
    {
        ProvidenciaBuilder construtor = new();
        return new(construtor.Aberta(), new ConcessaoDaProvidencia(construtor.Concessao, NomeDoPerfil.Reidratar(CenarioDaProvidencia.PerfilNome)));
    }

    private static IVerificadorDeAcesso Verificador()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, chamada.ArgAt<PermissionRequirement>(0))));
        return verificador;
    }
}

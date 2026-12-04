namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Perfis;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AceitePendenteNaLeituraDoPerfilTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Negado, 4)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Permitido, 1)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.IdentidadeIncompleta, 2)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Impedido, 3)]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado, 0)]
    public async Task AvaliarLeitura_ComPermissoesAlternativas_RespeitaPrioridade(
        ResultadoDoAcesso primeiro, ResultadoDoAcesso demais, int esperado)
    {
        IVerificadorDeAcesso verificador = Verificador(primeiro, demais);

        AcessoAvaliado acesso = await AcessoDaVersao.AvaliarLeituraDoPerfilAsync(verificador, Guid.Empty, CancellationToken.None);

        acesso.Should().Be((AcessoAvaliado)esperado);
    }

    [Fact]
    public async Task AvaliarLeitura_AceitePendente_DevolveErroCompartilhadoEmVezDeNaoEncontrado()
    {
        IVerificadorDeAcesso verificador = Verificador(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Negado);
        AcessoAvaliado acesso = await AcessoDaVersao.AvaliarLeituraDoPerfilAsync(verificador, Guid.Empty, CancellationToken.None);

        acesso.Recusa(PerfilErros.LeituraNegada)!.Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Negado, true)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Permitido, true)]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado, false)]
    public async Task EtapaPermitida_SemPermissaoDaEtapa_RespondeConformeOMotivo(
        ResultadoDoAcesso gestao, ResultadoDoAcesso protecao, bool pendente)
    {
        PermissionRequirement requisito = CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.PerfisManter).Requisito;
        AcessoDasEtapas acesso = new(DecisaoDeAcessoDeTeste.Tomada(gestao, requisito), DecisaoDeAcessoDeTeste.Tomada(protecao, requisito));

        Result<EtapaDaVersao> resultado = await acesso.EtapaPermitidaAsync(EtapaDaVersao.GestaoDeAcessos, Substitute.For<IVerificadorDeAcesso>(), CancellationToken.None);

        resultado.Error!.Code.Should().Be(pendente ? ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente : PerfilErrorCodes.SemPermissaoNaEtapa);
    }

    private static IVerificadorDeAcesso Verificador(ResultadoDoAcesso primeiro, ResultadoDoAcesso demais)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        int chamadas = 0;
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
            Task.FromResult(DecisaoDeAcessoDeTeste.Tomada(chamadas++ == 0 ? primeiro : demais, chamada.ArgAt<PermissionRequirement>(0))));
        return verificador;
    }
}

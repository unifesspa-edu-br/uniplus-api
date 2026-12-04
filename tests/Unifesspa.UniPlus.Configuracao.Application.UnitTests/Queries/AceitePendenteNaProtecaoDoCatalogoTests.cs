namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AceitePendenteNaProtecaoDoCatalogoTests
{
    [Fact]
    public async Task Solicitar_CadastroComAceitePendente_DevolveErroCompartilhadoSemLerItens()
    {
        ITipoDocumentoRepository tipos = Substitute.For<ITipoDocumentoRepository>();
        SolicitacaoDaProtecaoDoCatalogo solicitacao = new(tipos, Substitute.For<IDadoCandidatoRepository>(),
            Substitute.For<IAtoDaProtecaoDoCatalogoRepository>(), Substitute.For<IUnitOfWork>(),
            Substitute.For<ITitularesDaPermissao>(), Substitute.For<TimeProvider>());
        (Result<SolicitacaoDaProtecaoDto> resposta, _) = await solicitacao.SolicitarAsync(
            new SolicitarAprovacaoDaProtecaoCommand([]), VerificadorComPendencia(), new AtorDoAto("emissor", "conta", null), CancellationToken.None);

        resposta.Error.Should().BeEquivalentTo(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
        await tipos.DidNotReceiveWithAnyArgs().ListarPendentesPorIdAsync(default!, default);
    }

    [Fact]
    public async Task Listar_SemAlternativaPermitida_DevolveAceitePendente()
    {
        IVerificadorDeAcesso verificador = VerificadorComPendencia();
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarProtecaoDoCatalogoQueryHandler.Handle(
            new ListarProtecaoDoCatalogoQuery(null), Substitute.For<ITipoDocumentoRepository>(),
            Substitute.For<IDadoCandidatoRepository>(), verificador, CancellationToken.None);

        resultado.Error.Should().BeEquivalentTo(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact]
    public async Task Verificar_CadastroPendente_ErroDaSolicitacaoPreservaPendencia()
    {
        Result<AcessoAoCatalogoDeProtecao> acesso = await AcessoAoCatalogoDeProtecao.VerificarAsync(VerificadorComPendencia(), CancellationToken.None);

        acesso.Value.ErroDosCadastros(tipos: true, dados: false)
            .Should().BeEquivalentTo(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact]
    public async Task Listar_CadastroPendenteEOutroPermitido_NaoLeCadastroPendente()
    {
        ITipoDocumentoRepository tipos = Substitute.For<ITipoDocumentoRepository>();
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarProtecaoDoCatalogoQueryHandler.Handle(
            new ListarProtecaoDoCatalogoQuery(null), tipos, Substitute.For<IDadoCandidatoRepository>(),
            VerificadorComPendencia(permitirDados: true), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await tipos.DidNotReceiveWithAnyArgs().ListarSemProtecaoAprovadaAsync(default);
    }

    private static IVerificadorDeAcesso VerificadorComPendencia(bool permitirDados = false)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
        {
            PermissionRequirement requisito = chamada.ArgAt<PermissionRequirement>(0);
            ResultadoDoAcesso resultado = requisito.Permissao == PermissaoConfiguracao.TiposDocumentoManter.Codigo
                ? ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente
                : permitirDados && requisito.Permissao == PermissaoConfiguracao.DadosCandidatoManter.Codigo
                    ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado;
            return Task.FromResult(DecisaoDeAcessoDeTeste.Tomada(resultado, requisito, chamada.ArgAt<ResourceContext?>(1)));
        });
        return verificador;
    }
}

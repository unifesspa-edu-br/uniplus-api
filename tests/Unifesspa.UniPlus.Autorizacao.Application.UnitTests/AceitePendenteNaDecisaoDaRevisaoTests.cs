namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Revisoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AceitePendenteNaDecisaoDaRevisaoTests
{
    [Fact]
    public async Task Confirmar_AceitePendente_RecusaSemGravar()
    {
        Cenario cenario = new();
        Result resultado = await ConfirmarItemDaRevisaoCommandHandler.Handle(new(Guid.Empty, Guid.Empty),
            cenario.Preparo, cenario.Verificador, cenario.UnidadeDeTrabalho, cenario.Usuario, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
        await cenario.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await cenario.Revisoes.DidNotReceiveWithAnyArgs().ObterParaAlterarAsync(default, default);
    }

    [Fact]
    public async Task Revogar_AceitePendente_RecusaSemGravar()
    {
        Cenario cenario = new();
        Result resultado = await RevogarItemDaRevisaoCommandHandler.Handle(new(Guid.Empty, Guid.Empty, null),
            cenario.Preparo, cenario.Revogacao, cenario.Verificador, cenario.UnidadeDeTrabalho, cenario.Usuario, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
        await cenario.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await cenario.Revisoes.DidNotReceiveWithAnyArgs().ObterParaAlterarAsync(default, default);
    }

    private sealed class Cenario
    {
        public Cenario()
        {
            Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
                DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente,
                    chamada.ArgAt<PermissionRequirement>(0))));
            Usuario.Issuer.Returns("emissor");
            Usuario.UserId.Returns("conta");
            Preparo = new(Revisoes, Concessoes, Papel, Substitute.For<IIncompatibilidadeDosPapeis>(),
                new CenarioDaGovernancaDaVersao.RelogioFixo(DateTimeOffset.UnixEpoch));
            Revogacao = new(Concessoes, Papel, UnidadeDeTrabalho);
        }

        public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IRevisaoDeAcessosRepository Revisoes { get; } = Substitute.For<IRevisaoDeAcessosRepository>();
        public IConcessaoRepository Concessoes { get; } = Substitute.For<IConcessaoRepository>();
        public IPapelDoRepresentante Papel { get; } = Substitute.For<IPapelDoRepresentante>();
        public IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();
        public IUserContext Usuario { get; } = Substitute.For<IUserContext>();
        public PreparoDaDecisaoDoItem Preparo { get; }
        public RevogacaoDaConcessao Revogacao { get; }
    }
}

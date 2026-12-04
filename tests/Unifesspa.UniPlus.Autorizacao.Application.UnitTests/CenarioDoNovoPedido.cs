namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.RevisoesDasConcessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Governance.Contracts;

/// <summary>
/// A conferência do novo pedido montada com as leituras que cada teste configura: sem configuração, o perfil não existe, a
/// unidade não existe, o pedido ativo igual não existe e ninguém tem papel incompatível.
/// </summary>
internal sealed class CenarioDoNovoPedido
{
    private readonly IConcessaoRepository _concessoes = Substitute.For<IConcessaoRepository>();

    public ITermoDeConfidencialidadeRepository Termos { get; } = Substitute.For<ITermoDeConfidencialidadeRepository>();

    public IIncompatibilidadeDosPapeis Papeis { get; } = Substitute.For<IIncompatibilidadeDosPapeis>();

    public IPedidoDeConcessaoRepository Pedidos { get; } = Substitute.For<IPedidoDeConcessaoRepository>();

    private ILeitorDeUnidade Unidades { get; } = Substitute.For<ILeitorDeUnidade>();

    public CenarioDoNovoPedido ComPerfil(Perfil perfil)
    {
        _concessoes.ObterParaConcederAsync(perfil.Id, Arg.Any<CancellationToken>()).Returns(perfil);

        return this;
    }

    public CenarioDoNovoPedido ComUnidade(Guid unidadeId)
    {
        Unidades.ObterPorIdAsync(unidadeId, Arg.Any<CancellationToken>()).Returns(
            new UnidadeView(unidadeId, "CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", null, "Centro", true, null));

        return this;
    }

    public CenarioDoNovoPedido ComPapelIncompativel()
    {
        Papeis.TemPapelIncompativelAsync(default!, default, default, default).ReturnsForAnyArgs(true);

        return this;
    }

    public CenarioDoNovoPedido ComPedidoAtivoIgual()
    {
        Pedidos.ExisteAtivoIgualAsync(default!, default, default, default).ReturnsForAnyArgs(true);

        return this;
    }

    public ConferenciaDoNovoPedido Conferencia() =>
        new(
            new PerfilParaPedir(_concessoes, Substitute.For<IRevisaoDasConcessoesRepository>(), Relogio),
            ApoioDoPedido.Dominios,
            ApoioDoPedido.Catalogo,
            new ConsultasDoNovoPedido(Unidades, new FixacaoDoTermo(Termos, ApoioDoPedido.Catalogo), Papeis, Pedidos),
            Relogio);

    private static CenarioDaGovernancaDaVersao.RelogioFixo Relogio { get; } = new(ApoioDoPedido.Agora);
}

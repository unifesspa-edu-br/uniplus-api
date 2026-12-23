namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ListarCadastrosDaBancaQueryHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_QuemConsulta_VeTodosSoQuandoConduz(bool conduz)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz);
        FiltroDeCadastros filtro = new(SituacaoDoCadastroNaBanca.EmAnalise, "LB_PPI", Guid.CreateVersion7());

        await cenario.ListarAsync(filtro);

        await cenario.Reader.Received(1).ListarAsync(Arg.Is<PedidoDeCadastros>(pedido => pedido.Filtro == filtro &&
            pedido.Visiveis == new CadastrosVisiveis(cenario.Banca.Id, cenario.Designacao!.Id, conduz)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_QuemAvalia_NaoRecebeComQuemOCadastroEsta()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz: false);
        Guid versao = cenario.Publicar();
        CadastroRecebido meu = cenario.Receber(versao, cenario.Designacao);
        CadastroRecebido disponivel = cenario.Receber(versao);
        cenario.Listar(meu, disponivel);

        ListaDeCadastrosDaBanca lista = (await cenario.ListarAsync()).Value!;

        lista.Total.Should().Be(2);
        lista.Itens.Should().Equal(SemQuemAvalia(meu, "EM_ANALISE", comigo: true), SemQuemAvalia(disponivel, "DISPONIVEL", comigo: false));
        await cenario.Designacoes.DidNotReceiveWithAnyArgs().ObterNomesAsync(default!, default, default);
    }

    [Fact]
    public async Task Handle_QuemConduz_RecebeComQuemOCadastroEsta()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz: true);
        DesignacaoNaBanca outra = cenario.Designar(new("emissor-de-teste", "outra"));
        CadastroRecebido deOutra = cenario.Receber(cenario.Publicar(), outra);
        cenario.Listar(deOutra);
        cenario.Designacoes.ObterNomesAsync(default!, default, default).ReturnsForAnyArgs(new Dictionary<Guid, string?> { [outra.Id] = null });

        ListaDeCadastrosDaBanca lista = (await cenario.ListarAsync()).Value!;

        lista.Itens.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { AtribuidaAMim = false, AtribuidaA = new AvaliadorDoCadastroDto(outra.Id, null) });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_PaginaComCadastros_RegistraUmAcessoPorInscricaoPelaPermissaoExercida(bool conduz)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz);
        Guid versao = cenario.Publicar();
        cenario.Listar(cenario.Receber(versao), cenario.Receber(versao));
        string exercida = (conduz ? PermissaoSelecao.AvaliacoesConduzir : PermissaoSelecao.AvaliacoesAvaliar).Requisito.Permissao;

        await cenario.ListarAsync();

        await cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Is<DecisaoPermitida>(decisao => decisao.Requisito.Permissao == exercida),
            ResourceTiposSelecao.Inscricao, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == cenario.Processo.InscricaoId), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PaginaVazia_NaoRegistraAcessoAInscricao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz: false);

        (await cenario.ListarAsync()).Value!.Itens.Should().BeEmpty();

        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_RegistroDeAcessoFalho_NaoEntregaALista()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz: false);
        cenario.Listar(cenario.Receber(cenario.Publicar()));
        cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException());

        await cenario.Invoking(static alvo => alvo.ListarAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_PermissaoOuDesignacaoEncerrada_RespondeComoProcessoInexistenteSemLer(bool semDesignacao)
    {
        CenarioDaConsultaDosCadastros cenario = semDesignacao ? Cenario(conduz: false) : new();
        if (semDesignacao) cenario.Designacao = null;

        Result<ListaDeCadastrosDaBanca> resultado = await cenario.ListarAsync();

        resultado.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await cenario.Reader.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_VersaoDaChamadaIlegivel_FalhaEmVezDeOmitirOCadastro()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz: false);
        cenario.Listar(cenario.Receber(Guid.CreateVersion7()));

        await cenario.Invoking(static alvo => alvo.ListarAsync()).Should().ThrowAsync<InvalidOperationException>();
    }

    private static CadastroDaBancaDto SemQuemAvalia(CadastroRecebido cadastro, string situacao, bool comigo) =>
        new(cadastro.Avaliacao.Id, new("LB_PPI", "LB_PPI"), new(cadastro.Encaminhamento.ChamadaId, CenarioDaConsultaDosCadastros.NumeroDaChamadaRecebida), situacao, comigo, null);

    private static CenarioDaConsultaDosCadastros Cenario(bool conduz) =>
        conduz ? new(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConduzir) : new(PermissaoSelecao.AvaliacoesAvaliar);
}

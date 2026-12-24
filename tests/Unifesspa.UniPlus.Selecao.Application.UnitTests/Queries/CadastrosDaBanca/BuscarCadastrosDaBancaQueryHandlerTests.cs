namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.Core;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class BuscarCadastrosDaBancaQueryHandlerTests
{
    [Fact]
    public async Task Handle_TermoESituacaoInvalidos_RecusaOsDoisSemProcurarNemRegistrar()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(new("ab", Situacao: "INEXISTENTE"));

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("termo", AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido),
            ("situacao", FiltroPedidoDeCadastros.SituacaoDaBuscaInvalida));
        LeiturasDeCadastros(cenario).Should().BeEmpty();
        cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData(" jo ")]
    public async Task Handle_TermoCurtoOuAusente_Recusa(string? termo)
    {
        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await Cenario().BuscarAsync(new(termo));

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido);
    }

    [Fact]
    public async Task Handle_PeloNome_AchaPalavrasEmQualquerOrdemSemAcento()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        (CadastroRecebido kevin, _) = Pessoas(cenario, PersonasDeTeste.NomeKevinCarvalho, PersonasDeTeste.NomeFernandaDrumond);

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(new("CARVÁLHO kev"));

        resultado.Value!.Itens.Should().ContainSingle().Which.AvaliacaoId.Should().Be(kevin.Avaliacao.Id);
        resultado.Value.Itens[0].Nome.Should().Be(PersonasDeTeste.NomeKevinCarvalho);
        resultado.Value.HaMais.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_PalavraQueFaltaNoNome_NaoAcha()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Pessoas(cenario, PersonasDeTeste.NomeKevinCarvalho, PersonasDeTeste.NomeFernandaDrumond);

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(new("kevin drumond"));

        resultado.Value!.Itens.Should().BeEmpty();
        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Theory]
    [InlineData("ariel", 1)]
    [InlineData("fernanda", 0)]
    public async Task Handle_PessoaComNomeSocial_AchaSoPeloNomeDeExibicao(string termo, int achados)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Pessoas(cenario, PersonasDeTeste.NomeSocialFernandaDrumond, PersonasDeTeste.NomeKevinCarvalho);

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(new(termo));

        resultado.Value!.Itens.Should().HaveCount(achados);
    }

    [Fact]
    public async Task Handle_PeloNome_RegistraABuscaNaBancaAntesDeDecifrarEOMostradoAntesDeResponder()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        (CadastroRecebido kevin, _) = Pessoas(cenario, PersonasDeTeste.NomeKevinCarvalho, PersonasDeTeste.NomeFernandaDrumond);

        await cenario.BuscarAsync(new("kevin"));

        Received.InOrder(() =>
        {
            _ = cenario.Verificador.RegistrarDesfechoAsync(Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes =>
                decisoes.Cast<DecisaoPermitida>().Single().Resource.Banca!.BancaId == cenario.Banca.Id), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
            _ = cenario.Identificacao.LerNomesAsync(cenario.Processo.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = cenario.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == kevin.Encaminhamento.InscricaoId), true, Arg.Any<CancellationToken>());
        });
        await cenario.Identificacao.ReceivedWithAnyArgs(1).LerNomesAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_RegistroDaBuscaFalho_NaoDecifraNome()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Pessoas(cenario, PersonasDeTeste.NomeKevinCarvalho, PersonasDeTeste.NomeFernandaDrumond);
        cenario.Verificador.RegistrarDesfechoAsync(default!, default, default).ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException());

        await cenario.Invoking(static alvo => alvo.BuscarAsync(new("kevin"))).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData("kevin")]
    [InlineData("2027")]
    public async Task Handle_RegistroDoQueSeMostraFalho_NaoEntregaResultado(string termo)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        (CadastroRecebido kevin, _) = Pessoas(cenario, PersonasDeTeste.NomeKevinCarvalho, PersonasDeTeste.NomeFernandaDrumond);
        cenario.AcharPeloNumero(kevin);
        cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException());

        await cenario.Invoking(alvo => alvo.BuscarAsync(new(termo))).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        cenario.Numeros.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ComAlgarismo_RegistraOQueSeMostraAntesDeDecifrar()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        (CadastroRecebido kevin, _) = Pessoas(cenario, PersonasDeTeste.NomeKevinCarvalho, PersonasDeTeste.NomeFernandaDrumond);
        cenario.AcharPeloNumero(kevin);

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(new(" 7000 "));

        resultado.Value!.Itens.Should().ContainSingle().Which.Nome.Should().Be(PersonasDeTeste.NomeKevinCarvalho);
        Received.InOrder(() =>
        {
            _ = cenario.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = cenario.Identificacao.LerNomesAsync(cenario.Processo.ProcessoId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == kevin.Encaminhamento.InscricaoId), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_ComAlgarismo_NaoProcuraNomeNemRegistraBusca()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();

        await cenario.BuscarAsync(new(" 7000 "));

        await cenario.Reader.Received(1).ListarPorNumeroAsync(new CadastrosVisiveis(cenario.Banca.Id), Arg.Any<FiltroDeCadastros>(), "7000", 101,
            Arg.Any<CancellationToken>());
        await cenario.Reader.DidNotReceiveWithAnyArgs().ListarTodosAsync(default!, default!, default);
        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Theory]
    [InlineData("pessoa", 100, false)]
    [InlineData("pessoa", 101, true)]
    [InlineData("2027", 100, false)]
    [InlineData("2027", 101, true)]
    public async Task Handle_MaisDeCemAchados_DevolveCemEAvisaQueHaMais(string termo, int quantidade, bool haMais)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid versao = cenario.Publicar();
        CadastroRecebido[] cadastros = [.. Enumerable.Range(0, quantidade).Select(_ => cenario.Receber(versao))];
        cenario.Filtrar(cadastros);
        cenario.AcharPeloNumero(cadastros);

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(new(termo));

        resultado.Value!.Itens.Select(static item => item.AvaliacaoId).Should().Equal(cadastros.Take(100).Select(static item => item.Avaliacao.Id));
        resultado.Value.HaMais.Should().Be(haMais);
    }

    [Theory]
    [InlineData("kevin")]
    [InlineData("2027")]
    public async Task Handle_ComFiltros_ProcuraSoNaBancaDeQuemConsultaEDentroDeles(string termo)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid chamada = Guid.CreateVersion7();

        await cenario.BuscarAsync(new(termo, "EM_ANALISE", "LB_PPI", chamada, AtribuidaAMim: true));

        LeiturasDeCadastros(cenario).Should().ContainSingle().Which.GetArguments().Take(2).Should().Equal(
            new CadastrosVisiveis(cenario.Banca.Id),
            new FiltroDeCadastros(Domain.Enums.SituacaoDoCadastroNaBanca.EmAnalise, "LB_PPI", chamada) { DesignacaoId = cenario.Designacao!.Id });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_PermissaoOuDesignacaoEncerrada_RespondeComoProcessoInexistenteSemProcurar(bool semDesignacao)
    {
        CenarioDaConsultaDosCadastros cenario = semDesignacao ? Cenario() : new();
        if (semDesignacao) cenario.Designacao = null;

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(new("ab", Situacao: "INEXISTENTE"));

        resultado.Errors.Should().ContainSingle().Which.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        cenario.Reader.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_TextoProcurado_NaoApareceNaImpressaoDoPedidoNemNaRecusa()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        string longo = string.Join(' ', Enumerable.Repeat(PersonasDeTeste.NomeKevinCarvalho, 5));
        PedidoDeBuscaNosCadastros pedido = new(longo);

        Result<ResultadoDaBuscaNosCadastrosDto> resultado = await cenario.BuscarAsync(pedido);

        new BuscarCadastrosDaBancaQuery(cenario.Processo.ProcessoId, cenario.Ato, pedido).ToString().Should().NotContain("Kevin");
        resultado.Error!.Message.Should().NotContain("Kevin");
    }

    /// <summary>Dois cadastros da banca, cada um de uma inscrição com o nome de exibição informado.</summary>
    private static (CadastroRecebido Primeiro, CadastroRecebido Segundo) Pessoas(CenarioDaConsultaDosCadastros cenario, string primeiro, string segundo)
    {
        Guid versao = cenario.Publicar();
        CadastroRecebido um = cenario.Receber(versao, inscricaoId: Guid.CreateVersion7());
        CadastroRecebido outro = cenario.Receber(versao, inscricaoId: Guid.CreateVersion7());
        cenario.Filtrar(um, outro);
        cenario.Identificacao.LerNomesAsync(default, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, string>
        {
            [um.Encaminhamento.InscricaoId] = primeiro,
            [outro.Encaminhamento.InscricaoId] = segundo,
        });
        return (um, outro);
    }

    private static CenarioDaConsultaDosCadastros Cenario() => new(PermissaoSelecao.AvaliacoesAvaliar);

    // A leitura das versões das chamadas, que diz em quais a banca vota, não é uma procura de cadastros.
    private static IEnumerable<ICall> LeiturasDeCadastros(CenarioDaConsultaDosCadastros cenario) => cenario.Reader.ReceivedCalls()
        .Where(static chamada => chamada.GetMethodInfo().Name != nameof(ICadastrosDaBancaReader.ListarVersoesDasChamadasAsync));
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConvocadosDaBiopsicossocial;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConsultaDosConvocadosTests
{
    private readonly CenarioDosConvocados _cenario = new();

    [Fact(DisplayName = "Quem não enviou aparece, com número, nome, modalidade e os tipos de deficiência, na ordem da convocação")]
    public async Task Listar_SemEnvio_Aparece()
    {
        ConvocacaoView comNome = _cenario.QueInformou("FISICA", "VISUAL");
        _cenario.Dados.ComNome(comNome, PersonasDeTeste.NomeSocialFernandaDrumond);
        ConvocacaoView semNada = _cenario.Dados.QueEnviou(CenarioDosConvocados.Pcd);

        PaginaDeConvocadosDaBiopsicossocial pagina = (await _cenario.ListarAsync()).Value!;

        pagina.Itens.Should().BeEquivalentTo(
            [Item(comNome, PersonasDeTeste.NomeSocialFernandaDrumond, "FISICA", "VISUAL"), Item(semNada, null)]);
        pagina.Itens.Select(static item => item.ConvocacaoId).Should().BeInAscendingOrder();
        pagina.Total.Should().BeNull();
    }

    [Fact(DisplayName = "Quem informou deficiência e foi convocado em modalidade fora da avaliação não aparece")]
    public async Task Listar_DeficienciaSemModalidadeDaAvaliacao_NaoAparece()
    {
        ConvocacaoView daAvaliacao = _cenario.QueInformou("VISUAL");
        _cenario.Dados.ComDeficiencia(_cenario.Dados.Convocada(CenarioDosConvocados.ForaDaAvaliacao), "VISUAL");

        Convocacoes(await _cenario.ListarAsync()).Should().Equal(daAvaliacao.Id);
    }

    [Fact(DisplayName = "Os filtros e a busca valem juntos, e o total é o da relação filtrada")]
    public async Task Listar_FiltrosEBusca_ValemJuntos()
    {
        ConvocacaoView procurada = _cenario.DeNome(PersonasDeTeste.NomeKevinCarvalho);
        _cenario.Dados.ComDeficiencia(procurada, "VISUAL", "FISICA");
        _cenario.Dados.ComDeficiencia(_cenario.DeNome(PersonasDeTeste.NomeKevinCarvalho), "FISICA");
        _cenario.Dados.ComDeficiencia(_cenario.DeNome(PersonasDeTeste.NomeFernandaDrumond), "VISUAL");

        Result<PaginaDeConvocadosDaBiopsicossocial> pagina = await _cenario.ListarAsync(
            new("carvalho kevin", "VISUAL", CenarioDosConvocados.Pcd), incluirTotal: true);

        Convocacoes(pagina).Should().Equal(procurada.Id);
        pagina.Value!.Total.Should().Be(1);
    }

    [Theory(DisplayName = "O tipo de deficiência ou a modalidade desconhecidos trazem a relação vazia, sem registro por inscrição")]
    [InlineData("OUTRA", null)]
    [InlineData(null, "OUTRA")]
    public async Task Listar_FiltroDesconhecido_VemVazia(string? tipo, string? modalidade)
    {
        _cenario.QueInformou("VISUAL");

        Convocacoes(await _cenario.ListarAsync(new(null, tipo, modalidade))).Should().BeEmpty();
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "A busca fora do tamanho é recusada no campo, antes de decidir o acesso e de ler pessoa")]
    public async Task Listar_BuscaCurta_Recusa()
    {
        _cenario.QueInformou("VISUAL");

        Result<PaginaDeConvocadosDaBiopsicossocial> recusada = await _cenario.ListarAsync(new("ab", null, null));

        recusada.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should()
            .Equal(("busca", AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido));
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
        _cenario.Dados.Dados.Respostas.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A página seguinte continua a lista e não vale para outros filtros")]
    public async Task Listar_EmPaginas_ContinuaSoComOsMesmosFiltros()
    {
        Guid[] ordem = [.. new[] { _cenario.QueInformou("VISUAL").Id, _cenario.QueInformou("VISUAL").Id }.Order()];

        Result<PaginaDeConvocadosDaBiopsicossocial> primeira = await _cenario.ListarAsync(limite: 1);
        Result<PaginaDeConvocadosDaBiopsicossocial> segunda = await _cenario.ListarAsync(limite: 1, depois: primeira.Value!.Proximo);
        Func<Task> comOutroFiltro = () => _cenario.ListarAsync(new(null, "VISUAL", null), limite: 1, depois: primeira.Value.Proximo);

        Convocacoes(primeira).Concat(Convocacoes(segunda)).Should().Equal(ordem);
        segunda.Value!.Proximo.Should().BeNull();
        await comOutroFiltro.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    [Fact(DisplayName = "Cada inscrição mostrada é registrada antes de ler quem é a pessoa, e só as da página")]
    public async Task Listar_RegistraAsMostradasAntesDeLer()
    {
        ConvocacaoView primeira = new[] { _cenario.QueInformou("VISUAL"), _cenario.QueInformou("VISUAL") }.MinBy(static c => c.Id)!;

        await _cenario.ListarAsync(limite: 1);

        Received.InOrder(() =>
        {
            RegistroDasMostradas(primeira);
            LeituraDeNomes(quantos: 1);
            LeituraDeDeficiencias(quantos: 1);
        });
        RegistroDoPedido(vezes: 0);
    }

    [Theory(DisplayName = "O filtro de deficiência e a busca por nome registram o pedido antes de ler o dado de todos")]
    [InlineData(null, "VISUAL")]
    [InlineData("kevin", null)]
    public async Task Listar_LeDadoDeTodos_RegistraOPedidoAntes(string? busca, string? tipo)
    {
        ConvocacaoView procurada = _cenario.DeNome(PersonasDeTeste.NomeKevinCarvalho);
        _cenario.Dados.ComDeficiencia(procurada, "VISUAL");
        _cenario.DeNome(PersonasDeTeste.NomeFernandaDrumond);

        await _cenario.ListarAsync(new(busca, tipo, null));

        Received.InOrder(() =>
        {
            RegistroDoPedido();
            if (tipo is null) LeituraDeNomes(quantos: 2);
            else LeituraDeDeficiencias(quantos: 2);
            RegistroDasMostradas(procurada);
        });
    }

    [Fact(DisplayName = "Quando o registro das inscrições mostradas falha, nada é lido nem entregue")]
    public async Task Listar_RegistroDasMostradasFalha_NaoEntrega()
    {
        _cenario.QueInformou("VISUAL");
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(Falha());

        Func<Task> listar = () => _cenario.ListarAsync();

        await listar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        NadaLido();
    }

    [Fact(DisplayName = "Quando o registro do pedido falha, a relação filtrada e o resumo não leem deficiência")]
    public async Task Consultas_RegistroDoPedidoFalha_NaoLeem()
    {
        _cenario.QueInformou("VISUAL");
        _cenario.Verificador.RegistrarDesfechoAsync(default!, default, default).ReturnsForAnyArgs(Falha());

        Func<Task> filtrar = () => _cenario.ListarAsync(new(null, "VISUAL", null));
        Func<Task> resumir = () => _cenario.ResumirAsync();

        await filtrar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await resumir.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        NadaLido();
    }

    [Fact(DisplayName = "Só se lê o tipo de deficiência: nem CID nem outro dado da inscrição")]
    public async Task Listar_LeSoOTipoDeDeficiencia()
    {
        _cenario.QueInformou("VISUAL");

        await _cenario.ListarAsync();

        await _cenario.Dados.Dados.Respostas.DidNotReceive().LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Is<RespostasPedidas>(static pedidas => pedidas.Dados.Any(static dado => dado != "TIPO_DEFICIENCIA")), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O texto do pedido, da linha e da página não traz o que foi procurado nem a pessoa")]
    public async Task ToString_NaoTrazDados()
    {
        _cenario.QueInformou("VISUAL");
        FiltrosDosConvocadosDaBiopsicossocial filtros = new(null, "VISUAL", null);

        PaginaDeConvocadosDaBiopsicossocial pagina = (await _cenario.ListarAsync(filtros)).Value!;

        filtros.ToString().Should().Be(nameof(FiltrosDosConvocadosDaBiopsicossocial));
        pagina.ToString().Should().Be(nameof(PaginaDeConvocadosDaBiopsicossocial));
        pagina.Itens[0].ToString().Should().Be(nameof(ConvocadoDaBiopsicossocialDto));
    }

    private static Task Falha() => Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker")));

    private static IEnumerable<Guid> Convocacoes(Result<PaginaDeConvocadosDaBiopsicossocial> pagina) =>
        pagina.Value!.Itens.Select(static item => item.ConvocacaoId);

    private static ConvocadoDaBiopsicossocialDto Item(ConvocacaoView convocacao, string? nome, params string[] tipos) => new()
    {
        ConvocacaoId = convocacao.Id,
        NumeroInscricao = CenarioDaIndicacao.Numero(convocacao.InscricaoId),
        Nome = nome,
        Modalidade = new(CenarioDosConvocados.Pcd, ModalidadesNoCadastroDeTeste.NomeDe(CenarioDosConvocados.Pcd)),
        Deficiencias = [.. tipos.Select(static tipo => new TipoDeDeficienciaNaAnaliseDto(tipo, tipo))],
    };

    private void NadaLido()
    {
        _cenario.Dados.Numeros.ReceivedCalls().Should().BeEmpty();
        _cenario.Dados.Identificacao.ReceivedCalls().Should().BeEmpty();
        _cenario.Dados.Dados.Respostas.ReceivedCalls().Should().BeEmpty();
    }

    private void RegistroDoPedido(int vezes = 1) => _ = _cenario.Verificador.Received(vezes).RegistrarDesfechoAsync(
        Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());

    private void RegistroDasMostradas(ConvocacaoView unica) => _ = _cenario.Verificador.Received(1).RegistrarParaCadaAsync(
        Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == unica.InscricaoId), true, Arg.Any<CancellationToken>());

    private void LeituraDeNomes(int quantos) => _ = _cenario.Dados.Identificacao.Received(1).LerNomesAsync(
        _cenario.Dados.ProcessoId, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == quantos), Arg.Any<CancellationToken>());

    private void LeituraDeDeficiencias(int quantos) => _ = _cenario.Dados.Dados.Respostas.Received(1).LerAsync(
        Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == quantos), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>());
}

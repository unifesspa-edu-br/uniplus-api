namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;

public sealed class ConsultaDosRecursosSemBancaTests
{
    private readonly CenarioDaConsultaDosRecursos _cenario = new();

    [Fact(DisplayName = "O registro das inscrições antecede a leitura dos números e dos nomes")]
    public async Task ListarAsync_RecursosExibidos_RegistraAntesDeLerDados()
    {
        RecursoQueAguardaBanca primeiro = _cenario.Adicionar();
        RecursoQueAguardaBanca segundo = _cenario.Adicionar();
        _cenario.Preparar();
        await _cenario.ListarAsync();
        Received.InOrder(() =>
        {
            _ = _cenario.Encaminhamento.Julgamentos.ListarParaEncaminharAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(primeiro.InscricaoId) && ids.Contains(segundo.InscricaoId)), true, Arg.Any<CancellationToken>());
            _ = _cenario.Encaminhamento.Julgamentos.ListarParaEncaminharAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Numeros.LerAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "A negativa de acesso impede a leitura dos números e dos nomes")]
    public async Task ListarAsync_AcessoNegado_DevolveFalhaSemLerDados()
    {
        _cenario.Adicionar();
        _cenario.Preparar();
        _cenario.Acesso = ResultadoDoAcesso.Negado;
        Result<PaginaDeRecursosSemBanca> resultado = await _cenario.ListarAsync();
        resultado.IsFailure.Should().BeTrue();
        SemLeituraDePessoas();
    }

    [Fact(DisplayName = "A falha ao gravar o acesso interrompe a consulta antes de ler os dados")]
    public async Task ListarAsync_RegistroNaoGravado_PropagaExcecaoSemLerDados()
    {
        _cenario.Adicionar();
        _cenario.Preparar();
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException())));
        Func<Task> listar = () => _cenario.ListarAsync();
        await listar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        SemLeituraDePessoas();
    }

    [Fact(DisplayName = "A mesma inscrição é registrada em cada unidade que apresenta um recurso")]
    public async Task ListarAsync_MesmaInscricaoEmDuasUnidades_RegistraEmCadaUnidade()
    {
        RecursoQueAguardaBanca primeiro = _cenario.Adicionar();
        _cenario.Adicionar(primeiro.InscricaoId, _cenario.OutraEtapaId);
        _cenario.Preparar();
        await _cenario.ListarAsync();
        await RegistrouNaUnidade(_cenario.UnidadeId, primeiro.InscricaoId);
        await RegistrouNaUnidade(_cenario.OutraUnidadeId, primeiro.InscricaoId);
    }

    [Fact(DisplayName = "Dois recursos da mesma inscrição no mesmo lugar geram um registro")]
    public async Task ListarAsync_MesmaInscricaoNoMesmoLugar_RegistraUmaVez()
    {
        RecursoQueAguardaBanca primeiro = _cenario.Adicionar();
        _cenario.Adicionar(primeiro.InscricaoId);
        _cenario.Preparar();
        await _cenario.ListarAsync();
        await RegistrouNaUnidade(_cenario.UnidadeId, primeiro.InscricaoId);
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
            Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O recurso fora de chamada traz nome e número sem consultar chamadas")]
    public async Task ListarAsync_ForaDeChamada_DevolveDadosSemChamadaOuModalidade()
    {
        _cenario.Adicionar();
        _cenario.Preparar();
        RecursoSemBancaDto item = (await _cenario.ListarAsync()).Value!.Itens.Should().ContainSingle().Subject;
        item.Nome.Should().Be("Pessoa");
        item.NumeroInscricao.Should().Be("123");
        item.Chamada.Should().BeNull();
        item.Modalidade.Should().BeNull();
        await _cenario.Chamadas.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
    }

    [Fact(DisplayName = "A segunda página contém apenas o terceiro recurso e informa o total")]
    public async Task ListarAsync_TresRecursosComLimiteDois_DevolveTerceiroNaSegundaPagina()
    {
        _cenario.Adicionar();
        _cenario.Adicionar();
        _cenario.Adicionar();
        _cenario.Preparar();
        PaginaDeRecursosSemBanca primeira = (await _cenario.ListarAsync(2)).Value!;
        PaginaDeRecursosSemBanca segunda = (await _cenario.ListarAsync(2, primeira.Proximo)).Value!;
        segunda.Itens.Select(static item => item.JulgamentoId).Should().Equal(_cenario.Recursos.OrderBy(static item => item.JulgamentoId).Last().JulgamentoId);
        segunda.Total.Should().Be(3);
    }

    [Fact(DisplayName = "O recurso que deixou de aguardar não aparece")]
    public async Task ListarAsync_RecursoNaoAguardaMais_NaoExibe()
    {
        _cenario.Adicionar();
        RecursoQueAguardaBanca presente = _cenario.Adicionar();
        _cenario.Julgamentos.RemoveAt(0);
        _cenario.Preparar();
        PaginaDeRecursosSemBanca pagina = (await _cenario.ListarAsync()).Value!;
        pagina.Itens.Select(static item => item.JulgamentoId).Should().Equal(presente.JulgamentoId);
    }

    [Fact(DisplayName = "Inscrição sem número interrompe a consulta sem citar a inscrição")]
    public async Task ListarAsync_InscricaoSemNumero_NaoCitaAInscricao()
    {
        RecursoQueAguardaBanca recurso = _cenario.Adicionar();
        _cenario.Preparar();
        _cenario.TemNumero = false;
        Func<Task> listar = () => _cenario.ListarAsync();
        (await listar.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should()
            .Contain(recurso.JulgamentoId.ToString()).And.NotContain(recurso.InscricaoId.ToString());
        recurso.ToString().Should().NotContain(recurso.InscricaoId.ToString());
    }

    [Fact(DisplayName = "O recurso em reexame não aparece, não conta no total e não gera registro de acesso")]
    public async Task ListarAsync_RecursoEmReexame_NaoExibeNemRegistra()
    {
        RecursoQueAguardaBanca recurso = _cenario.Adicionar();
        _cenario.EmReexame(recurso);
        _cenario.Preparar();
        PaginaDeRecursosSemBanca pagina = (await _cenario.ListarAsync()).Value!;
        pagina.Itens.Should().BeEmpty();
        pagina.Total.Should().Be(0);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        SemLeituraDePessoas();
    }

    [Fact(DisplayName = "Com o recurso do meio em reexame, o limite de um dá duas páginas e total dois")]
    public async Task ListarAsync_RecursoDoMeioEmReexame_PaginaSemEleETotalDois()
    {
        _cenario.Adicionar();
        _cenario.Adicionar();
        _cenario.Adicionar();
        RecursoQueAguardaBanca[] ordenados = [.. _cenario.Recursos.OrderBy(static item => item.IdDaLinha)];
        _cenario.EmReexame(ordenados[1]);
        _cenario.Preparar();
        PaginaDeRecursosSemBanca primeira = (await _cenario.ListarAsync(1)).Value!;
        PaginaDeRecursosSemBanca segunda = (await _cenario.ListarAsync(1, primeira.Proximo)).Value!;
        primeira.Itens.Select(static item => item.JulgamentoId).Should().Equal(ordenados[0].JulgamentoId);
        segunda.Itens.Select(static item => item.JulgamentoId).Should().Equal(ordenados[2].JulgamentoId);
        primeira.Total.Should().Be(2);
        segunda.Total.Should().Be(2);
        segunda.Proximo.Should().BeNull();
    }

    [Fact(DisplayName = "Antes do fim do prazo, o recurso com documento por concluir continua na lista")]
    public async Task ListarAsync_AntesDoFimDoPrazoComDocumentoPorConcluir_Exibe()
    {
        RecursoQueAguardaBanca recurso = _cenario.Adicionar();
        _cenario.EmReexame(recurso);
        _cenario.AntesDoFimDoPrazo(recurso);
        _cenario.Preparar();
        PaginaDeRecursosSemBanca pagina = (await _cenario.ListarAsync()).Value!;
        pagina.Itens.Select(static item => item.JulgamentoId).Should().Equal(recurso.JulgamentoId);
        pagina.Total.Should().Be(1);
    }

    [Fact(DisplayName = "Concluído o reexame, o recurso volta à lista")]
    public async Task ListarAsync_ReexameConcluido_Exibe()
    {
        RecursoQueAguardaBanca recurso = _cenario.Adicionar();
        _cenario.EmReexame(recurso, 0);
        _cenario.Preparar();
        PaginaDeRecursosSemBanca pagina = (await _cenario.ListarAsync()).Value!;
        pagina.Itens.Select(static item => item.JulgamentoId).Should().Equal(recurso.JulgamentoId);
        pagina.Total.Should().Be(1);
    }

    [Fact(DisplayName = "Com todos os recursos em reexame, a lista vem vazia sem ler dados de pessoas")]
    public async Task ListarAsync_TodosEmReexame_DevolveListaVaziaSemLerPessoas()
    {
        _cenario.EmReexame(_cenario.Adicionar());
        _cenario.EmReexame(_cenario.Adicionar());
        _cenario.Preparar();
        PaginaDeRecursosSemBanca pagina = (await _cenario.ListarAsync()).Value!;
        pagina.Itens.Should().BeEmpty();
        pagina.Total.Should().Be(0);
        SemLeituraDePessoas();
    }

    private void SemLeituraDePessoas()
    {
        _cenario.Numeros.ReceivedCalls().Should().BeEmpty();
        _cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
        _cenario.Encaminhamento.Avaliacoes.ReceivedCalls().Should().BeEmpty();
    }

    private Task RegistrouNaUnidade(Guid unidade, Guid inscricao) =>
        _cenario.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Resource.UnidadeProprietariaId == unidade), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(inscricao)), true, Arg.Any<CancellationToken>());

    [Theory(DisplayName = "A página vazia devolve o total somente quando pedido e não faz outras leituras")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ListarAsync_PaginaVazia_DevolveTotalQuandoPedido(bool incluirTotal)
    {
        IJulgamentosDeRecurso julgamentos = Substitute.For<IJulgamentosDeRecurso>();
        julgamentos.ListarQueAguardamBancaAsync(default, default!, default).ReturnsForAnyArgs(Array.Empty<RecursoQueAguardaBanca>());
        ConsultaDosRecursosSemBanca consulta = new(julgamentos, new PaginadorEmMemoria(), null!, null!, null!, null!, null!);
        ListarRecursosSemBancaQuery query = new(new(Guid.NewGuid(), Guid.NewGuid(), []),
            new(null, null, 10, PaginationDirection.Next), incluirTotal);
        Result<PaginaDeRecursosSemBanca> resultado = await consulta.ListarAsync(query, CancellationToken.None);
        resultado.Value!.Itens.Should().BeEmpty();
        resultado.Value.Total.Should().Be(incluirTotal ? 0 : null);
        await julgamentos.DidNotReceiveWithAnyArgs().ListarParaEncaminharAsync(default, default!, default);
    }
}

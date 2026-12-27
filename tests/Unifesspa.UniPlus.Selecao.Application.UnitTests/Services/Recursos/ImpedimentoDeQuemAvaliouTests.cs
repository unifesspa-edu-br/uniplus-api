namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A banca que declara que quem avaliou não julga o recurso deixa de julgar o de quem algum integrante em exercício avaliou, e a
/// resposta é a de quem não tem permissão (UNI-REQ-0477). Sem saber quem avaliou, nenhum ato é aceito. O julgamento já
/// decidido não está sujeito a isso: a banca continua vendo o que decidiu, e os atos são recusados porque ele está concluído.
/// </summary>
public sealed class ImpedimentoDeQuemAvaliouTests
{
    private const string SemPermissao = "ProcessoSeletivo.NaoEncontrado";

    private static readonly PessoaDaBanca DeFora = new("emissor", "de-fora");

    [Theory(DisplayName = "Com um integrante que avaliou a pessoa, todo ato da banca responde como a quem não tem permissão e nada é gravado")]
    [InlineData("propor")]
    [InlineData("votar")]
    [InlineData("encerrar")]
    [InlineData("devolver")]
    [InlineData("decidir")]
    public async Task Impedida_AtosDaVotacao(string ato)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram(cenario.Vice.Pessoa, DeFora);

        (await AtoAsync(cenario, ato)).Should().ContainSingle().Which.Error.Code.Should().Be(SemPermissao);

        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "Com um integrante que avaliou a pessoa, ninguém assume nem atribui o recurso")]
    [InlineData("assumir")]
    [InlineData("atribuir")]
    public async Task Impedida_Atribuicao(string ato)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada(umaSoPessoa: true);
        cenario.Avaliaram(cenario.Vice.Pessoa);
        cenario.Atua(cenario.Integrante);

        (await AtoAsync(cenario, ato)).Should().ContainSingle().Which.Error.Code.Should().Be(SemPermissao);

        cenario.Julgamento.Atribuicoes.Should().BeEmpty();
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Com um integrante que avaliou a pessoa, a consulta não encontra o julgamento e nada é decifrado")]
    public async Task Impedida_Consulta()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram(cenario.Integrante.Pessoa);

        (await cenario.ConsultarAsync()).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(SemPermissao);

        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
        cenario.Motivos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Um integrante que avaliou impede a banca mesmo que falte o registro de outra avaliação do item")]
    public async Task Impedida_ComOutraAvaliacaoSemRegistro()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.AnalisesDaChamada(
            (cenario.Julgamento.InscricaoId, [cenario.Integrante.Pessoa]), (cenario.Julgamento.InscricaoId, []));

        (await cenario.ConsultarAsync()).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(SemPermissao);
    }

    [Fact(DisplayName = "Com um integrante que avaliou a pessoa, a lista de quem pode receber o recurso não a encontra")]
    public async Task Impedida_PessoasQuePodemReceber()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada(umaSoPessoa: true);
        cenario.Avaliaram(cenario.Integrante.Pessoa);

        (await cenario.ListarPessoasAsync()).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(SemPermissao);
    }

    [Fact(DisplayName = "Quem avaliou e não atua nesta banca não a impede")]
    public async Task QuemAvaliouDeFora_BancaJulga()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram(DeFora);

        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A análise de outra inscrição da chamada não conta")]
    public async Task OutraInscricao_NaoConta()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.AnalisesDaChamada((cenario.Julgamento.InscricaoId, [DeFora]), (Guid.CreateVersion7(), [cenario.Vice.Pessoa]));

        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Só as análises do item contestado contam: a de outra análise da mesma pessoa não diz quem avaliou")]
    public async Task OutraAnalise_NaoConta()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        AvaliacaoNaAnalise deOutraAnalise = new(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), null, cenario.Julgamento.InscricaoId);
        cenario.Avaliacoes.ListarDasInscricoesAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([deOutraAnalise]);
        cenario.Avaliacoes.ListarQuemAvaliouAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { deOutraAnalise.AvaliacaoId }.ToLookup(static id => id, static _ => DeFora));

        (await cenario.RegistrarPropostaAsync()).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada);
    }

    [Theory(DisplayName = "Sem o registro de quem avaliou, o ato é recusado como regra que o sistema não aplica, e a consulta mostra o julgamento")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SemRegistro_Recusa(bool haAnaliseSemNinguem)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        if (haAnaliseSemNinguem) { cenario.Avaliaram(); }

        (await cenario.RegistrarPropostaAsync()).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada);
        (await cenario.ConsultarAsync()).IsSuccess.Should().BeTrue();
        (await cenario.ListarPessoasAsync()).Value.Should().BeEmpty();
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quando a pessoa não concluiu o envio, ninguém avaliou e a banca julga")]
    public async Task SemEnvio_BancaJulga()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.NaoConcluiuOEnvio();

        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Banca que não declara o impedimento julga o recurso que um integrante avaliou, sem consultar quem avaliou")]
    public async Task SemDeclaracao_NaoConsulta()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada(impede: false);
        cenario.Avaliaram(cenario.Vice.Pessoa);

        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();

        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default!, default!, default);
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarQuemAvaliouAsync(default!, default);
    }

    [Fact(DisplayName =
        "Na banca que não declara a opção, em que uma só pessoa decide, quem deu o parecer na análise documental da pessoa assume e decide o recurso dela")]
    public async Task SemDeclaracaoEUmaSoPessoa_QuemDeuOParecerAssumeEDecide()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada(impede: false, umaSoPessoa: true);
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        cenario.Avaliaram(cenario.Integrante.Pessoa);
        cenario.Atua(cenario.Integrante);

        (await AssumirAsync(cenario)).IsSuccess.Should().BeTrue();
        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).IsSuccess.Should().BeTrue();

        cenario.Julgamento.Decisao!.DecididaPorContaId.Should().Be(cenario.Integrante.Pessoa.ContaId);
    }

    [Fact(DisplayName = "O impedimento vale pela composição de agora: quem avaliou e está substituído deixa a banca julgar")]
    public async Task QuemAvaliouSubstituido_BancaJulga()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram(cenario.Vice.Pessoa);
        cenario.Banca.Substituir(cenario.Vice, cenario.Banca.Suplente("suplente"), de: 1, ate: 5);

        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O impedimento vale pela composição de agora: o suplente que avaliou impede enquanto substitui")]
    public async Task SubstitutoQueAvaliou_Impede()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        DesignacaoNaBanca suplente = cenario.Banca.Suplente("suplente");
        cenario.Banca.Substituir(cenario.Vice, suplente, de: 1, ate: 5);
        cenario.Avaliaram(suplente.Pessoa);

        (await cenario.RegistrarPropostaAsync()).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(SemPermissao);
    }

    [Fact(DisplayName = "O julgamento decidido de quem um integrante avaliou é consultado, com a inscrição registrada antes de decifrar")]
    public async Task Decidido_ConsultaRegistraAntesDeDecifrar()
    {
        CenarioDaBancaQueJulga cenario = await DecididoAntesDeIntegrarQuemAvaliouAsync();

        JulgamentoDeRecursoParaABancaDto consulta = (await cenario.ConsultarAsync()).ValorEsperado();

        consulta.DecisaoDoRecurso!.Justificativa.Should().Be(CenarioDaBancaQueJulga.Justificativa);
        Received.InOrder(() =>
        {
            _ = cenario.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == cenario.Julgamento.InscricaoId),
                resourceEhInscricao: true, Arg.Any<CancellationToken>());
            _ = cenario.Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Sem conseguir registrar o acesso ao julgamento decidido, a consulta falha sem decifrar nem ler dado da pessoa")]
    public async Task Decidido_RegistroFalha_NadaEhDecifrado()
    {
        CenarioDaBancaQueJulga cenario = await DecididoAntesDeIntegrarQuemAvaliouAsync();
        cenario.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("falha de teste")));

        await cenario.Invoking(static julgado => julgado.ConsultarAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
        cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Na lista e no total, o julgamento decidido de quem um integrante avaliou aparece, e o pendente não")]
    public async Task Decidido_NaListaENoTotal()
    {
        CenarioDaBancaQueJulga cenario = await DecididoAntesDeIntegrarQuemAvaliouAsync();
        JulgamentoDeRecurso pendente = PendenteDeOutraPessoa(cenario);
        cenario.AnalisesDaChamada(
            (cenario.Julgamento.InscricaoId, [cenario.Vice.Pessoa]), (pendente.InscricaoId, [cenario.Vice.Pessoa]));

        ListarJulgamentosDeRecursoDaBancaResult lista = await ListarAsync(cenario, cenario.Julgamento, pendente);

        lista.Items.Should().ContainSingle().Which.Id.Should().Be(cenario.Julgamento.Id);
        lista.Total.Should().Be(1);
    }

    [Theory(DisplayName = "No julgamento decidido, o ato da banca com quem avaliou é recusado porque o julgamento está concluído")]
    [InlineData("propor", false)]
    [InlineData("votar", false)]
    [InlineData("encerrar", false)]
    [InlineData("devolver", false)]
    [InlineData("decidir", false)]
    [InlineData("assumir", true)]
    [InlineData("atribuir", true)]
    public async Task Decidido_AtosRecusadosPorConcluido(string ato, bool umaSoPessoa)
    {
        CenarioDaBancaQueJulga cenario = await DecididoAntesDeIntegrarQuemAvaliouAsync(umaSoPessoa);

        IEnumerable<string> recusas = (await AtoAsync(cenario, ato)).Select(static recusa => recusa.Error.Code);

        recusas.Should().Contain(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido).And.NotContain(SemPermissao);
        cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
    }

    // A banca decide quando quem avaliou não a integra; só depois a pessoa que avaliou está entre os integrantes.
    private static async Task<CenarioDaBancaQueJulga> DecididoAntesDeIntegrarQuemAvaliouAsync(bool umaSoPessoa = false)
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada(umaSoPessoa: umaSoPessoa);
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(SentidoDoMotivo.Desfavoravel);
        cenario.Escolher(motivo);
        cenario.Avaliaram(DeFora);
        await (umaSoPessoa ? AssumirEProporAsync(cenario) : cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel));
        (await cenario.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).ValorEsperado();

        cenario.Avaliaram(cenario.Vice.Pessoa);
        cenario.Cifrador.ClearReceivedCalls();
        cenario.Identificacao.ClearReceivedCalls();
        cenario.UnidadeDeTrabalho.ClearReceivedCalls();
        return cenario;
    }

    private static async Task AssumirEProporAsync(CenarioDaBancaQueJulga cenario)
    {
        cenario.Atua(cenario.Integrante);
        (await AssumirAsync(cenario)).ValorEsperado();
        (await cenario.RegistrarPropostaAsync()).ValorEsperado();
    }

    private static JulgamentoDeRecurso PendenteDeOutraPessoa(CenarioDaBancaQueJulga cenario)
    {
        JulgamentoDeRecurso pendente = JulgamentoDeRecurso.Abrir(
            cenario.Julgamento.ProcessoSeletivoId, Guid.CreateVersion7(), cenario.Julgamento.Contestada, BancaDeTeste.Dia(0));
        cenario.Receber(CenarioDaBancaQueJulga.FimDoPrazo, pendente);
        pendente.Encaminhar(CenarioDaBancaQueJulga.BancaId, cenario.VersaoRegente.Id, BancaDeTeste.Dia(0)).ValorEsperado();
        return pendente;
    }

    // A página e o total saem dos julgamentos que o filtro deixa passar.
    private static async Task<ListarJulgamentosDeRecursoDaBancaResult> ListarAsync(
        CenarioDaBancaQueJulga cenario, params JulgamentoDeRecurso[] daBanca)
    {
        cenario.Julgamentos.ListarEncaminhadosABancaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(daBanca);
        cenario.Julgamentos.ListarDaBancaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<FiltroDaListaDeJulgamentos>(),
                Arg.Any<PaginaPedida>(), Arg.Any<CancellationToken>())
            .Returns(pedido => Pagina(daBanca, pedido.Arg<FiltroDaListaDeJulgamentos>()));
        ListarJulgamentosDeRecursoDaBancaQuery consulta = new(cenario.Julgamento.ProcessoSeletivoId, cenario.Ato,
            Situacao: null, new(null, null, 10, PaginationDirection.Next, IncluirTotal: true));

        return (await ListarJulgamentosDeRecursoDaBancaQueryHandler.Handle(consulta, cenario.Julgamentos, cenario.Montagem,
            cenario.AcessoAoJulgamento, cenario.Relogio, cenario.Protegidos, CancellationToken.None)).ValorEsperado();
    }

    private static PaginaDeJulgamentos Pagina(JulgamentoDeRecurso[] daBanca, FiltroDaListaDeJulgamentos filtro)
    {
        JulgamentoDeRecurso[] itens = [.. daBanca.Where(julgamento => filtro.SoEstes!.Contains(julgamento.Id))];
        return new(itens, null, null, itens.Length, filtro.InstanteSeForAPrimeiraPagina);
    }

    private static Task<Result<ReciboDaAssuncaoDoRecursoDto>> AssumirAsync(CenarioDaBancaQueJulga cenario) =>
        AssumirRecursoDoJulgamentoCommandHandler.Handle(
            new(cenario.Alvo(julgamentoId: null)), cenario.SobTrava(), cenario.Gravacao(), CancellationToken.None);

    private static async Task<IReadOnlyList<FieldError>> AtoAsync(CenarioDaBancaQueJulga cenario, string ato) => ato switch
    {
        "propor" => (await cenario.RegistrarPropostaAsync().ConfigureAwait(false)).Errors,
        "votar" => (await cenario.VotarAsync("FAVORAVEL").ConfigureAwait(false)).Errors,
        "encerrar" => (await cenario.EncerrarAsync().ConfigureAwait(false)).Errors,
        "devolver" => (await cenario.DevolverAsync().ConfigureAwait(false)).Errors,
        "decidir" => (await cenario.DecidirAsync(Guid.CreateVersion7()).ConfigureAwait(false)).Errors,
        "assumir" => (await AssumirAsync(cenario).ConfigureAwait(false)).Errors,
        "atribuir" => (await AtribuirRecursoDoJulgamentoCommandHandler.Handle(
            new(cenario.Alvo(julgamentoId: null), cenario.Integrante.Id, AtribuicaoVistaId: null, "Justificativa fictícia."), cenario.SobTrava(),
            new(cenario.Designacoes, cenario.Inscricoes), cenario.Cifrador, cenario.Gravacao(), CancellationToken.None)
            .ConfigureAwait(false)).Errors,
        _ => throw new ArgumentOutOfRangeException(nameof(ato), ato, "Ato desconhecido."),
    };
}

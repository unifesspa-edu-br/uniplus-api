namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cada item da lista traz a decisão contestada, o encaminhamento que vale, o fim do prazo que termina por último e a situação
/// no instante da consulta, se uma só pessoa decide e com quem ele está, com o número, o nome e a análise contestada de quem
/// recorreu, depois de registrado o acesso a cada inscrição da página.
/// </summary>
public sealed class ListarJulgamentosDeRecursoDaBancaQueryHandlerTests
{
    private static readonly DateTimeOffset Fim = BancaDeTeste.Dia(5);
    private static readonly PaginaPedida Pedida = new("chave", Guid.CreateVersion7(), 2, PaginationDirection.Next, IncluirTotal: true);

    private CenarioDaBancaQueJulga _cenario = new();
    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();
    private readonly Dictionary<Guid, PrazoDaDecisaoRecorrida> _prazoDasDecisoes = [];
    private readonly FakeTimeProvider _relogio = new(Fim.AddDays(-2));

    [Theory(DisplayName = "O julgamento sem decisão aguarda até o fim do prazo e, do instante do fim em diante, está pronto")]
    [InlineData(-1, "AGUARDANDO_FIM_DO_PRAZO")]
    [InlineData(0, "PRONTO_PARA_JULGAR")]
    [InlineData(1, "PRONTO_PARA_JULGAR")]
    public async Task SemDecisao_SituacaoPeloRelogio(int ticksDepoisDoFim, string esperada)
    {
        _relogio.SetUtcNow(Fim.AddTicks(ticksDepoisDoFim));
        NaBanca(ComRecursos(Aberto(), Fim));

        (await ListarAsync()).Items.Should().ContainSingle().Which.Situacao.Codigo.Should().Be(esperada);
    }

    [Fact(DisplayName = "O julgamento decidido continua na lista, como decidido, mesmo antes do fim do prazo")]
    public async Task Decidido_ContinuaNaLista()
    {
        _relogio.SetUtcNow(Fim.AddDays(-1));
        // O julgamento decidido de teste é encaminhado com outra versão, que aqui responde com o mesmo edital.
        _cenario.Processos.ObterVersaoDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_cenario.VersaoRegente);
        NaBanca(JulgamentoDecididoDeTeste.Decidir(ComRecursos(Aberto(), Fim)));

        (await ListarAsync()).Items.Should().ContainSingle().Which.Situacao.Codigo.Should().Be("DECIDIDO");
    }

    [Fact(DisplayName = "Com vários recursos vale o prazo que termina por último, e o julgamento aguarda por ele")]
    public async Task VariosRecursos_ValeOMaiorPrazo()
    {
        _relogio.SetUtcNow(Fim);
        NaBanca(ComRecursos(Aberto(), Fim.AddDays(-1), Fim.AddDays(2), Fim.AddDays(1)));

        JulgamentoDeRecursoDaBancaDto item = (await ListarAsync()).Items.Should().ContainSingle().Subject;

        item.FimDoPrazoDeRecurso.Should().Be(Fim.AddDays(2));
        item.Situacao.Codigo.Should().Be("AGUARDANDO_FIM_DO_PRAZO");
    }

    [Fact(DisplayName = "O item traz a decisão contestada e o último encaminhamento")]
    public async Task Item_DecisaoEUltimoEncaminhamento()
    {
        JulgamentoDeRecurso julgamento = ComRecursos(Aberto(), Fim);
        julgamento.Encaminhar(Guid.CreateVersion7(), _cenario.VersaoRegente.Id, BancaDeTeste.Dia(3)).IsSuccess.Should().BeTrue();
        NaBanca(julgamento);

        JulgamentoDeRecursoDaBancaDto item = (await ListarAsync()).Items.Should().ContainSingle().Subject;

        item.Id.Should().Be(julgamento.Id);
        item.Decisao.Should().BeEquivalentTo(ProjecaoDoRecurso.Decisao(julgamento.Contestada));
        item.EncaminhadoEm.Should().Be(BancaDeTeste.Dia(3));
    }

    [Fact(DisplayName = "A situação e a página pedidas vão ao repositório, e os cursores e o total dele voltam na resposta")]
    public async Task Pagina_RepassadaNosDoisSentidos()
    {
        (string, Guid) anterior = ("antes", Guid.CreateVersion7());
        (string, Guid) proximo = ("depois", Guid.CreateVersion7());
        NaBanca(new PaginaDeJulgamentos([], anterior, proximo, 7, _relogio.GetUtcNow()));

        ListarJulgamentosDeRecursoDaBancaResult resultado = await ListarAsync(SituacaoDoJulgamento.Decidido);

        (resultado.Items.Count, resultado.Anterior, resultado.Proximo, resultado.Total).Should().Be((0, anterior, proximo, 7));
        await _julgamentos.Received(1).ListarDaBancaAsync(_cenario.Julgamento.ProcessoSeletivoId, CenarioDaBancaQueJulga.BancaId,
            Arg.Is<FiltroDaListaDeJulgamentos>(filtro => filtro.Situacao == SituacaoDoJulgamento.Decidido
                && filtro.InstanteSeForAPrimeiraPagina == _relogio.GetUtcNow() && filtro.SoEstes!.Count == 0),
            Pedida, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A situação de cada item é a do instante da primeira página, mesmo com o prazo já encerrado no relógio")]
    public async Task PaginaSeguinte_SituacaoNoInstanteDaPrimeira()
    {
        _relogio.SetUtcNow(Fim.AddDays(1));
        NaBanca(new PaginaDeJulgamentos([ComRecursos(Aberto(), Fim)], null, null, null, Fim.AddDays(-1)));

        (await ListarAsync()).Items.Should().ContainSingle().Which.Situacao.Codigo.Should().Be("AGUARDANDO_FIM_DO_PRAZO");
    }

    [Fact(DisplayName = "Onde a banca vota, o item não traz atribuição, e a designação de quem consulta nem é lida")]
    public async Task BancaQueVota_SemAtribuicao()
    {
        NaBanca(ComRecursos(Aberto(), Fim));

        JulgamentoDeRecursoDaBancaDto item = (await ListarAsync()).Items.Should().ContainSingle().Subject;

        (item.DecididoPorUmaPessoa, item.Atribuicao).Should().Be((false, null));
        _cenario.Designacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Onde uma só pessoa decide, o item diz se o recurso está livre, com quem consulta ou com outra pessoa")]
    public async Task UmaSoPessoaDecide_ComQuemEstaORecurso()
    {
        _cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        foreach (RecursoDoJulgamento recurso in _cenario.Julgamento.Recursos)
        {
            _prazoDasDecisoes[recurso.DecisaoRecorridaId] = new(Fim, Fim, _cenario.VersaoRegente.Id);
        }

        NaBanca(_cenario.Julgamento);
        await ConferirAtribuicaoAsync("LIVRE");

        _cenario.Entregar(_cenario.Integrante);

        await ConferirAtribuicaoAsync("COM_OUTRA_PESSOA");
        _cenario.Atua(_cenario.Integrante);
        await ConferirAtribuicaoAsync("COM_VOCE");
    }

    [Fact]
    public async Task Listar_PessoaSubstituida_InformaQueAguardaNovaAtribuicao()
    {
        _cenario = CenarioDaBancaQueJulga.DeUmaSoPessoa();
        _cenario.Entregar(_cenario.Integrante);
        DesignacaoNaBanca suplente = _cenario.Banca.Suplente("suplente");
        _cenario.Banca.Substituir(_cenario.Integrante, suplente, 1, 4);
        _prazoDasDecisoes[_cenario.Julgamento.Recursos[0].DecisaoRecorridaId] = new(Fim, Fim, _cenario.VersaoRegente.Id);
        NaBanca(_cenario.Julgamento);

        await ConferirAtribuicaoAsync("AGUARDA_NOVA_ATRIBUICAO");
        await _cenario.Composicoes.Received(1).ObterDaBancaAsync(CenarioDaBancaQueJulga.BancaId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A versão que rege vários julgamentos da página é lida uma só vez")]
    public async Task VersaoRegente_LidaUmaVezPorPagina()
    {
        NaBanca(ComRecursos(Aberto(), Fim), ComRecursos(Aberto(), Fim), ComRecursos(Aberto(), Fim));

        (await ListarAsync()).Items.Should().HaveCount(3);

        await _cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(
            _cenario.Julgamento.ProcessoSeletivoId, _cenario.VersaoRegente.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O julgamento de quem um integrante avaliou fica fora das páginas e do total, e o dos demais permanece")]
    public async Task Impedido_ForaDaConsulta()
    {
        _cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        JulgamentoDeRecurso deOutraPessoa = ComRecursos(JulgamentoDeRecurso.Abrir(
            _cenario.Julgamento.ProcessoSeletivoId, Guid.CreateVersion7(), _cenario.Julgamento.Contestada, BancaDeTeste.Dia(0)), Fim);
        _prazoDasDecisoes[_cenario.Julgamento.Recursos[0].DecisaoRecorridaId] = new(Fim, Fim, _cenario.VersaoRegente.Id);
        Encaminhados(_cenario.Julgamento, deOutraPessoa);
        _cenario.AnalisesDaChamada((_cenario.Julgamento.InscricaoId, [_cenario.Vice.Pessoa]), (deOutraPessoa.InscricaoId, [new("emissor", "de-fora")]));
        NaBanca(new PaginaDeJulgamentos([], null, null, 1, _relogio.GetUtcNow()));

        await ListarAsync();

        await _julgamentos.Received(1).ListarDaBancaAsync(_cenario.Julgamento.ProcessoSeletivoId, CenarioDaBancaQueJulga.BancaId,
            Arg.Is<FiltroDaListaDeJulgamentos>(filtro => filtro.SoEstes!.SequenceEqual(new[] { deOutraPessoa.Id })),
            Pedida, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Do fim do prazo em diante, o julgamento que aguarda o reexame fica fora das páginas e do total")]
    public async Task AguardandoReexame_ForaDaConsulta()
    {
        _relogio.SetUtcNow(Fim);
        JulgamentoDeRecurso aguardando = ComRecursos(Aberto(), Fim);
        JulgamentoDeRecurso pronto = ComRecursos(Aberto(), Fim);
        _cenario.AguardarReexame(aguardando);
        NaBanca(new PaginaDeJulgamentos([], null, null, 1, _relogio.GetUtcNow()));
        Encaminhados(aguardando, pronto);

        await ListarAsync();

        await _julgamentos.Received(1).ListarDaBancaAsync(_cenario.Julgamento.ProcessoSeletivoId, CenarioDaBancaQueJulga.BancaId,
            Arg.Is<FiltroDaListaDeJulgamentos>(filtro => filtro.SoEstes!.SequenceEqual(new[] { pronto.Id })),
            Pedida, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Cada item traz o número, o nome e a análise contestada, e cada inscrição da página é registrada antes da leitura")]
    public async Task Pagina_IdentificaERegistraAntes()
    {
        JulgamentoDeRecurso semNome = ComRecursos(Aberto(), Fim);
        JulgamentoDeRecurso comNome = ComRecursos(Aberto(), Fim);
        _cenario.Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [comNome.InscricaoId] = CenarioDaBancaQueJulga.NomeDeQuemRecorre });
        NaBanca(semNome, comNome);

        IReadOnlyList<JulgamentoDeRecursoDaBancaDto> itens = (await ListarAsync()).Items;

        itens.Select(static item => (item.NumeroInscricao, item.Nome)).Should().Equal(
            (CenarioDaBancaQueJulga.NumeroDe(semNome.InscricaoId), null),
            (CenarioDaBancaQueJulga.NumeroDe(comNome.InscricaoId), CenarioDaBancaQueJulga.NomeDeQuemRecorre));
        itens.Should().OnlyContain(static item => item.AnaliseContestada.Nome.Length > 0 && item.AnaliseContestada.Chamada == null);
        itens.Should().OnlyContain(item => !item.ToString().Contains(item.NumeroInscricao, StringComparison.Ordinal));
        ConferirRegistroAntesDaLeitura(semNome.InscricaoId, comNome.InscricaoId);
    }

    [Fact(DisplayName = "Sem conseguir registrar o acesso, a lista falha sem ler número nem nome")]
    public async Task RegistroFalha_NadaEhLido()
    {
        NaBanca(ComRecursos(Aberto(), Fim));
        _cenario.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("falha de teste"))));

        await this.Invoking(static teste => teste.ListarAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        _cenario.Numeros.ReceivedCalls().Should().BeEmpty();
        _cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem a permissão de julgar, a lista recusa sem consultar julgamento algum")]
    public async Task SemPermissao_NadaEhLido()
    {
        _cenario.Negar(PermissaoSelecao.RecursosJulgar);

        (await ConsultarAsync()).IsFailure.Should().BeTrue();

        _julgamentos.ReceivedCalls().Should().BeEmpty();
        _cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem o registro de quem avaliou, o item permanece na lista sem indicar quem decide nem atribuição")]
    public async Task SemRegistroDeQuemAvaliou_SemAtribuicao()
    {
        _cenario = CenarioDaBancaQueJulga.DeUmaChamada(umaSoPessoa: true);
        foreach (RecursoDoJulgamento recurso in _cenario.Julgamento.Recursos)
        {
            _prazoDasDecisoes[recurso.DecisaoRecorridaId] = new(Fim, Fim, _cenario.VersaoRegente.Id);
        }

        _julgamentos.ListarEncaminhadosABancaAsync(_cenario.Julgamento.ProcessoSeletivoId, CenarioDaBancaQueJulga.BancaId, Arg.Any<CancellationToken>())
            .Returns([_cenario.Julgamento]);
        NaBanca(_cenario.Julgamento);

        JulgamentoDeRecursoDaBancaDto item = (await ListarAsync()).Items.Should().ContainSingle().Subject;

        (item.DecididoPorUmaPessoa, item.Atribuicao).Should().Be((false, null));
    }

    private void ConferirRegistroAntesDaLeitura(params Guid[] daPagina) =>
        Received.InOrder(() =>
        {
            _ = _cenario.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(daPagina)), resourceEhInscricao: true, Arg.Any<CancellationToken>());
            _ = _cenario.Numeros.LerAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Identificacao.LerNomesAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });

    private async Task ConferirAtribuicaoAsync(string situacao)
    {
        JulgamentoDeRecursoDaBancaDto item = (await ListarAsync()).Items.Should().ContainSingle().Subject;
        (item.DecididoPorUmaPessoa, item.Atribuicao!.Situacao.Codigo).Should().Be((true, situacao));
    }

    private JulgamentoDeRecurso Aberto() => JulgamentoDeRecurso.Abrir(_cenario.Julgamento.ProcessoSeletivoId, Guid.CreateVersion7(),
        RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao, BancaDeTeste.Dia(0));

    private JulgamentoDeRecurso ComRecursos(JulgamentoDeRecurso julgamento, params DateTimeOffset[] fins)
    {
        foreach (DateTimeOffset fim in fins)
        {
            DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(julgamento);
            _prazoDasDecisoes[recorrida.Id] = new(fim, fim, Guid.CreateVersion7());
            julgamento.Receber(recorrida);
        }

        julgamento.Encaminhar(CenarioDaBancaQueJulga.BancaId, _cenario.VersaoRegente.Id, BancaDeTeste.Dia(1));
        return julgamento;
    }

    private void NaBanca(params JulgamentoDeRecurso[] julgamentos) =>
        NaBanca(new PaginaDeJulgamentos(julgamentos, null, null, null, _relogio.GetUtcNow()));

    // A página só traz julgamentos encaminhados à banca.
    private void NaBanca(PaginaDeJulgamentos pagina)
    {
        if (pagina.Itens.Count > 0) { Encaminhados([.. pagina.Itens]); }

        _julgamentos.ListarDaBancaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<FiltroDaListaDeJulgamentos>(),
            Arg.Any<PaginaPedida>(), Arg.Any<CancellationToken>()).Returns(pagina);
    }

    private void Encaminhados(params JulgamentoDeRecurso[] julgamentos) =>
        _julgamentos.ListarEncaminhadosABancaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(julgamentos);

    private async Task<ListarJulgamentosDeRecursoDaBancaResult> ListarAsync(SituacaoDoJulgamento? situacao = null) =>
        (await ConsultarAsync(situacao)).ValorEsperado();

    // Os prazos são respondidos na hora da consulta porque há teste que troca o cenário.
    private Task<Result<ListarJulgamentosDeRecursoDaBancaResult>> ConsultarAsync(SituacaoDoJulgamento? situacao = null)
    {
        _cenario.Prazos.ObterPrazosDasDecisoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_prazoDasDecisoes);
        return ListarJulgamentosDeRecursoDaBancaQueryHandler.Handle(
            new(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Ato, situacao, Pedida),
            _julgamentos, _cenario.Montagem, _cenario.AcessoAoJulgamento, _relogio, _cenario.Protegidos, CancellationToken.None);
    }
}

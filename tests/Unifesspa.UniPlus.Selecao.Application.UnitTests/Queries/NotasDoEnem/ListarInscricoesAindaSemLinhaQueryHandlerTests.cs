namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListarInscricoesAindaSemLinhaQueryHandlerTests
{
    private static readonly Guid BancaDoAto = Guid.CreateVersion7();
    private static readonly Guid UnidadeDaBanca = Guid.CreateVersion7();
    private string _classeNome = "PESSOAL";
    private Guid _versaoAvaliada;

    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IInscricoesAindaSemLinhaDoEnemReader _leitor = Substitute.For<IInscricoesAindaSemLinhaDoEnemReader>();
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();

    [Fact]
    public async Task Listar_EdicaoSemImportacao_RepassaTodasAsInscricoesEnviadas()
    {
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid()];
        PrepararPagina(ids, null);
        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(Persona());
        resultado.Value!.Items.Select(i => i.Id).Should().Equal(ids);
        await _leitor.Received(1).ListarAsync(Arg.Is<PedidoDeInscricoesAindaSemLinha>(p =>
            p.ProcessoSeletivoId == _cenario.ProcessoId && p.EtapaProcessoId == _cenario.EtapaDoEnem.Id
            && p.EdicaoCodigo == "2025" && !p.IncluirTotal), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_ComCursor_RepassaChaveEContinuacoesDoLeitor()
    {
        Guid id = Guid.NewGuid();
        Guid cursorId = Guid.NewGuid();
        PrepararPagina([id], null);
        _leitor.ListarAsync(Arg.Any<PedidoDeInscricoesAindaSemLinha>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaDeInscricoesAindaSemLinha([id], ("anterior", id), ("proximo", id), null));
        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(Persona(), chave: "chave", cursorId: cursorId);
        resultado.Value!.Anterior.Should().Be(("anterior", id));
        resultado.Value.Proximo.Should().Be(("proximo", id));
        await _leitor.Received(1).ListarAsync(Arg.Is<PedidoDeInscricoesAindaSemLinha>(p =>
            p.AfterSortKey == "chave" && p.AfterId == cursorId), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, null)]
    public async Task Listar_TotalSomenteQuandoPedido_RepassaTotal(bool incluirTotal, int? total)
    {
        PrepararPagina([], total);
        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(Persona(), incluirTotal);
        resultado.Value!.Total.Should().Be(total);
        await _leitor.Received(1).ListarAsync(Arg.Is<PedidoDeInscricoesAindaSemLinha>(p => p.IncluirTotal == incluirTotal), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_EscopoInvalido_RepassaMesmaRecusaSemConsultarInscricoes()
    {
        Guid etapa = Guid.NewGuid();
        Result<EscopoDeNotasDoEnem> esperado = await Escopos().ResolverAsync(_cenario.ProcessoId, etapa, "2025", _cenario.VersaoId, false, CancellationToken.None);
        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(Persona(), etapa: etapa);
        resultado.Error.Should().Be(esperado.Error);
        await _leitor.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact]
    public async Task Listar_ConfiguracaoMudouDepoisDaAutorizacao_RecusaSemConsultarInscricoes()
    {
        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(Persona(), versao: Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _leitor.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Theory]
    [InlineData("PESSOAL", true, true)]
    [InlineData("PESSOAL", false, true)]
    [InlineData("PESSOAL", true, false)]
    [InlineData("PESSOAL", false, false)]
    [InlineData("IDENTIFICADOR", true, true)]
    [InlineData("IDENTIFICADOR", false, true)]
    [InlineData("IDENTIFICADOR", true, false)]
    [InlineData("IDENTIFICADOR", false, false)]
    public async Task Listar_PermissoesDeDados_ProjetaSomenteCamposPermitidos(string classe, bool pessoal, bool identificador)
    {
        _classeNome = classe;
        bool lerNome = classe == "PESSOAL" ? pessoal : identificador;
        PrepararPagina([Guid.NewGuid()], null);
        DecisoesDeAcessoDeTeste persona = Persona(pessoal, identificador);
        InscricaoDoProcessoDto item = (await ListarAsync(persona)).Value!.Items.Single();
        item.Nome?.Valor.Should().Be(lerNome ? PersonasDeTeste.NomeFernandaDrumond : null);
        item.Cpf?.Valor.Should().Be(identificador ? PersonasDeTeste.FernandaDrumond.Mascarado : null);
        item.NumeroInscricao.Should().Be("000001");
        item.Situacao.Should().NotBeNull();
        item.Ofertas.Should().NotBeNull();
        JsonSerializer.Serialize(item).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
        await _inscricoes.Received(1).ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Is<DadosPessoaisLidosNaListagem>(d => d.Nome == lerNome && d.Cpf == identificador
                && d.VersoesDoNome != null && d.VersoesDoNome.SequenceEqual(lerNome ? new[] { _versaoAvaliada } : Array.Empty<Guid>())), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Identificadores só são consultados na unidade da fase")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_IdentificadoresNaUnidadeConcedida_RespeitaUnidadeDaFase(bool naFase)
    {
        _classeNome = "IDENTIFICADOR";
        PrepararPagina([Guid.NewGuid()], null);
        DecisoesDeAcessoDeTeste persona = Persona(identificador: true).NaUnidade(
            PermissaoSelecao.DadosIdentificadoresConsultar, naFase ? UnidadeDaBanca : DecisoesDeAcessoDeTeste.UnidadeDona);
        InscricaoDoProcessoDto item = (await ListarAsync(persona)).Value!.Items.Single();
        item.Nome?.Valor.Should().Be(naFase ? PersonasDeTeste.NomeFernandaDrumond : null);
        item.Cpf?.Valor.Should().Be(naFase ? PersonasDeTeste.FernandaDrumond.Mascarado : null);
        await _inscricoes.Received(1).ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Is<DadosPessoaisLidosNaListagem>(d => d.Nome == naFase && d.Cpf == naFase
                && d.VersoesDoNome != null && d.VersoesDoNome.SequenceEqual(naFase ? new[] { _versaoAvaliada } : Array.Empty<Guid>())), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Só revelar não permite ler nome nem CPF")]
    public async Task Listar_SoRevelar_OmiteNomeECpfSemPedirLeitura()
    {
        _classeNome = "IDENTIFICADOR";
        PrepararPagina([Guid.NewGuid()], null);
        DecisoesDeAcessoDeTeste persona = new DecisoesDeAcessoDeTeste("diogo.souza", PermissaoSelecao.LotesDoRetornoDoInepConsultar, PermissaoSelecao.DadosIdentificadoresRevelar).DesignadaA(BancaDoAto);
        InscricaoDoProcessoDto item = (await ListarAsync(persona)).Value!.Items.Single();
        item.Nome.Should().BeNull();
        item.Cpf.Should().BeNull();
        await _inscricoes.Received(1).ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Is<DadosPessoaisLidosNaListagem>(d => !d.Nome && !d.Cpf
                && d.VersoesDoNome != null && d.VersoesDoNome.SequenceEqual(false ? new[] { _versaoAvaliada } : Array.Empty<Guid>())), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VersaoForaDaDecisao_OmiteNomeAntesDaLeitura(bool permiteNome)
    {
        PrepararPagina([Guid.NewGuid()], null);
        await ListarAsync(Persona(pessoal: permiteNome));
        NSubstitute.Core.ICall chamada = _inscricoes.ReceivedCalls().Single(c => c.GetMethodInfo().Name == "ObterResumosAsync");
        DadosPessoaisLidosNaListagem leitura = (DadosPessoaisLidosNaListagem)chamada.GetArguments()[2]!;
        leitura.VersoesDoNome.Should().BeEquivalentTo(permiteNome ? new[] { _versaoAvaliada } : []);
    }

    [Fact]
    public async Task Listar_SemClassesDeDados_OmiteCamposClassificados()
    {
        PrepararPagina([Guid.NewGuid()], null);
        DecisoesDeAcessoDeTeste persona = new DecisoesDeAcessoDeTeste("diogo.souza", PermissaoSelecao.LotesDoRetornoDoInepConsultar).DesignadaA(BancaDoAto);
        InscricaoDoProcessoDto item = (await ListarAsync(persona)).Value!.Items.Single();
        (item.Nome, item.Cpf, item.NumeroInscricao, item.Situacao, item.Ofertas, item.EnviadaEm)
            .Should().Be((null, null, null, null, null, null));
        string codigo = PermissaoSelecao.LotesDoRetornoDoInepConsultar.Codigo;
        await persona.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Registro.Permissao == codigo),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_InscricoesExibidas_AguardaRegistroDeTodas()
    {
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid()];
        PrepararPagina(ids, null);
        DecisoesDeAcessoDeTeste persona = Persona(true, true);
        TaskCompletionSource conclusao = new(TaskCreationOptions.RunContinuationsAsynchronously);
        persona.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(_ => conclusao.Task);
        Task<Result<ListarInscricoesAindaSemLinhaResult>> pendente = ListarAsync(persona);
        pendente.IsCompleted.Should().BeFalse();
        string codigo = PermissaoSelecao.DadosIdentificadoresConsultar.Codigo;
        await persona.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == codigo
            && d.Resource.UnidadeProprietariaId == UnidadeDaBanca && d.Resource.Banca != null), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(itens => itens.SequenceEqual(ids)), true, Arg.Any<CancellationToken>());
        conclusao.SetResult();
        (await pendente).Value!.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Listar_ConsultaNegada_RecusaSemLerInscricoesERegistraANegativa()
    {
        PrepararPagina([Guid.NewGuid()], null);
        DecisoesDeAcessoDeTeste persona = new DecisoesDeAcessoDeTeste("diogo.souza").DesignadaA(BancaDoAto);
        Result<ListarInscricoesAindaSemLinhaResult> resultado = await ListarAsync(persona);
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await _leitor.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
        await persona.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(d => d.Single() is DecisaoNegada), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_RegistroNaoGravado_NaoEntregaAPagina()
    {
        PrepararPagina([Guid.NewGuid()], null);
        DecisoesDeAcessoDeTeste persona = Persona(true, true);
        persona.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new InvalidOperationException("Falha no registro.")));
        Func<Task> consulta = async () => await ListarAsync(persona);
        await consulta.Should().ThrowAsync<InvalidOperationException>().WithMessage("Falha no registro.");
    }

    [Fact]
    public async Task Listar_PaginaVazia_NaoRegistraAcesso()
    {
        PrepararPagina([], 0);
        DecisoesDeAcessoDeTeste persona = Persona();
        (await ListarAsync(persona)).Value!.Items.Should().BeEmpty();
        await persona.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    private void PrepararPagina(Guid[] ids, int? total)
    {
        _leitor.ListarAsync(Arg.Any<PedidoDeInscricoesAindaSemLinha>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaDeInscricoesAindaSemLinha(ids, null, null, total));
        _inscricoes.ObterResumosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<ResumoDaInscricaoDoProcesso>)[.. ids.Select(id => new ResumoDaInscricaoDoProcesso(
                id, "000001", SituacaoInscricao.Enviada, Guid.NewGuid(), Guid.NewGuid(), null,
                PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.FernandaDrumond, DateTimeOffset.UtcNow))]);
    }

    private static DecisoesDeAcessoDeTeste Persona(bool pessoal = false, bool identificador = false)
    {
        List<PermissaoSelecao> permissoes = [PermissaoSelecao.LotesDoRetornoDoInepConsultar, PermissaoSelecao.DadosPublicosConsultar, PermissaoSelecao.DadosInternosConsultar];
        if (pessoal) permissoes.Add(PermissaoSelecao.DadosPessoaisConsultar);
        if (identificador) permissoes.Add(PermissaoSelecao.DadosIdentificadoresConsultar);
        if (pessoal && identificador) permissoes.Add(PermissaoSelecao.DadosSensiveisConsultar);
        return new DecisoesDeAcessoDeTeste("diogo.souza", [.. permissoes]).DesignadaA(BancaDoAto);
    }

    private static AtoAutorizadoDaBanca AtoDaBanca(Guid versao) =>
        new(versao, new UnidadeDaFase(Guid.CreateVersion7(), UnidadeDaBanca), Guid.CreateVersion7(), VinculosDaBanca.From(Guid.CreateVersion7(), BancaDoAto).Value!);

    private ResolvedorDoEscopoDeNotasDoEnem Escopos() => _cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento);

    private Task<Result<ListarInscricoesAindaSemLinhaResult>> ListarAsync(DecisoesDeAcessoDeTeste persona, bool incluirTotal = false, Guid? etapa = null, string? chave = null, Guid? cursorId = null, Guid? versao = null)
    {
        InscricaoAdministrativaDeTeste.Mundo mundo = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond, processoId: _cenario.ProcessoId)
            .Dado("NOME", _classeNome, TipoDeCampo.Texto, null).Montar();
        _versaoAvaliada = mundo.Processos.ObterVersoesAsync(_cenario.ProcessoId, default).Result[0].Id;
        IDecisoesDaRequisicao requisicao = Substitute.For<IDecisoesDaRequisicao>();
        ProjetorDaListagemDeInscricoes projetor = new(new ProjetorDeItens(persona.Verificador, requisicao),
            new PortaDePermissaoPorPar<PermissaoSelecao>(), mundo.Processos, mundo.Codecs, new AcessoAsInscricoesExibidas(persona.Verificador));
        return ListarInscricoesAindaSemLinhaQueryHandler.Handle(
            new(_cenario.ProcessoId, etapa ?? _cenario.EtapaDoEnem.Id, "2025", AtoDaBanca(versao ?? _cenario.VersaoId), chave, cursorId, 100, PaginationDirection.Next, incluirTotal),
            Escopos(), _leitor, _inscricoes, mundo.Processos, projetor, CancellationToken.None);
    }
}

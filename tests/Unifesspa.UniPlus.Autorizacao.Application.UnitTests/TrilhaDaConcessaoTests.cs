namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A trilha da concessão montada na leitura, com a origem e as providências solicitadas sobre ela (UNI-REQ-0375), cada
/// providência exposta registrada no registro de acesso (ADR-0153).
/// </summary>
public sealed class TrilhaDaConcessaoTests
{
    private const string Administrar = "autorizacao:concessoes:administrar";
    private const string Consultar = "autorizacao:concessoes:consultar";
    private const string Solicitar = "autorizacao:providencias:solicitar";

    private readonly IRevisaoDeAcessosRepository _revisoes = Substitute.For<IRevisaoDeAcessosRepository>();
    private readonly IRevisaoDasConcessoesRepository _revisoesDasConcessoes = Substitute.For<IRevisaoDasConcessoesRepository>();
    private readonly IProvidenciaRepository _providencias = Substitute.For<IProvidenciaRepository>();
    private readonly IEventosDaOrigem _origem = Substitute.For<IEventosDaOrigem>();
    private readonly ITermoDeConfidencialidadeRepository _termos = Substitute.For<ITermoDeConfidencialidadeRepository>();
    private readonly IConcessaoRepository _concessoes = Substitute.For<IConcessaoRepository>();

    private static EventoDaTrilhaDto PedidoCriadoAntesDaConcessao() =>
        EventoDaTrilhaDto.DaPessoa(
            TipoDoEventoDoHistoricoDaConcessao.PedidoCriado,
            ProvidenciaBuilder.Agora.AddDays(-31),
            new IdentidadeDto(ProvidenciaBuilder.Cecilia.Identidade.Emissor, ProvidenciaBuilder.Cecilia.Identidade.ContaId),
            null);

    [Fact(DisplayName = "A trilha traz a concessão, a origem, a providência e o atendimento, em ordem cronológica")]
    public async Task Montar_ComAProvidenciaEmOrdem()
    {
        ProvidenciaBuilder cenario = new();
        Providencia atendida = cenario.Aberta();
        atendida.Atender(cenario.Concessao, ProvidenciaBuilder.AtoDeDiogo(ProvidenciaBuilder.Agora.AddMinutes(30)), new DeclaracaoDoAtendimento(ProvidenciaBuilder.Motivo, ProvidenciaBuilder.Leandro.Email));
        _providencias.ListarDaConcessaoAsync(cenario.Concessao.Id, Arg.Any<CancellationToken>()).Returns([atendida]);
        _origem.Tipo.Returns(TipoDeOrigem.Pedido);
        _origem.ObterAsync(cenario.Concessao.OrigemId, Arg.Any<CancellationToken>())
            .Returns([PedidoCriadoAntesDaConcessao()]);

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterAsync(cenario.Concessao);

        trilha.Value!.Select(static e => e.Tipo.Codigo).Should().Equal("PEDIDO_CRIADO", "CONCEDIDA", "PROVIDENCIA_SOLICITADA", "REVOGADA", "PROVIDENCIA_ATENDIDA");
    }

    [Fact(DisplayName = "A concessão inexistente responde não encontrada a quem tem a permissão, sem nada registrado")]
    public async Task Obter_Inexistente_NaoEncontrada()
    {
        VerificadorDeTeste verificador = new("diogo.souza", [Administrar]);

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterInexistenteAsync(verificador);

        trilha.Error!.Code.Should().Be(ConcessaoErrorCodes.NaoEncontrada);
        verificador.Gravados.Should().BeEmpty();
        ConferirTrilhaNaoMontada();
    }

    [Fact(DisplayName = "Sem permissão, a concessão inexistente responde não encontrada e as duas recusas são gravadas sem id")]
    public async Task Obter_InexistenteSemPermissao_GravaAsDuasRecusasSemId()
    {
        VerificadorDeTeste verificador = new("cecilia.moura", [Solicitar]);

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterInexistenteAsync(verificador);

        trilha.Error!.Code.Should().Be(ConcessaoErrorCodes.NaoEncontrada);
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceId)).Should().Equal(
            (Administrar, false, null), (Consultar, false, null));
        ConferirTrilhaNaoMontada();
    }

    [Fact(DisplayName = "Cada providência exposta na trilha é registrada pela permissão que dá a leitura das providências")]
    public async Task Montar_RegistraCadaProvidencia()
    {
        ProvidenciaBuilder cenario = new();
        Providencia[] providencias = [cenario.Respondida(), cenario.Aberta()];
        _providencias.ListarDaConcessaoAsync(cenario.Concessao.Id, Arg.Any<CancellationToken>()).Returns(providencias);
        VerificadorDeTeste verificador = new("cecilia.moura", [Consultar, Solicitar]);

        await ObterAsync(cenario.Concessao, verificador);

        verificador.Gravados.Should().HaveCount(2);
        verificador.Gravados[0].Select(static r => (r.Permissao, r.ResourceTipo, r.ResourceId)).Should().Equal(
            (Consultar, "concessao", cenario.Concessao.Id));
        verificador.Gravados[1].Select(static r => (r.Permissao, r.ResourceTipo, r.ResourceId)).Should().Equal(
            providencias.Select(static p => (Solicitar, "providencia-sobre-concessao", (Guid?)p.Id)));
    }

    [Fact(DisplayName = "Quem não tem permissão de ler providências não as vê na trilha, e nenhuma recusa é registrada")]
    public async Task Montar_SemPermissaoDeLerProvidencias_Omite()
    {
        ProvidenciaBuilder cenario = new();
        _providencias.ListarDaConcessaoAsync(cenario.Concessao.Id, Arg.Any<CancellationToken>()).Returns([cenario.Aberta()]);
        VerificadorDeTeste verificador = new("leitor.de.concessoes", [Consultar]);

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterAsync(cenario.Concessao, verificador);

        trilha.Value!.Select(static e => e.Tipo.Codigo).Should().NotContain("PROVIDENCIA_SOLICITADA");
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceTipo)).Should().Equal(
            (Consultar, true, "concessao"));
    }

    [Fact(DisplayName = "Sem a permissão da concessão no instante da leitura, a trilha não é montada e as duas recusas são gravadas")]
    public async Task Obter_SemPermissaoDaConcessao_NaoMontaEGravaAsDuasRecusas()
    {
        Concessao concessao = new ProvidenciaBuilder().Concessao;
        VerificadorDeTeste verificador = new("cecilia.moura", [Solicitar]);

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterAsync(concessao, verificador);

        trilha.Error!.Code.Should().Be(ConcessaoErrorCodes.NaoEncontrada);
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceId)).Should().Equal(
            (Administrar, false, concessao.Id), (Consultar, false, concessao.Id));
        ConferirTrilhaNaoMontada();
    }

    [Theory(DisplayName = "Se o registro da concessão ou a recusa não podem ser gravados, a falha sobe sem a trilha ser montada")]
    [InlineData(Administrar)]
    [InlineData(Solicitar)]
    public async Task Obter_FalhaNoRegistro_NaoMontaATrilha(string permissao)
    {
        InvalidOperationException falha = new("registro indisponível");
        VerificadorDeTeste verificador = new("cecilia.moura", [permissao]) { FalhaAoRegistrar = falha };

        Func<Task> acao = () => ObterAsync(new ProvidenciaBuilder().Concessao, verificador);

        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
        ConferirTrilhaNaoMontada();
    }

    [Theory(DisplayName = "Com o termo de confidencialidade pendente, a trilha responde com o erro do aceite")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Obter_AceitePendente_DevolveErroCompartilhado(bool existe)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, chamada.ArgAt<PermissionRequirement>(0))));

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = existe
            ? await ObterAsync(new ProvidenciaBuilder().Concessao, verificador)
            : await ObterInexistenteAsync(verificador);

        trilha.Error!.Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
        ConferirTrilhaNaoMontada();
    }

    [Fact]
    public async Task Montar_ComAceiteNoUso_MostraPessoaEVersao()
    {
        Concessao concessao = new ProvidenciaBuilder().Concessao;
        VersaoDoTermoDeConfidencialidade versao = TermosDeTeste.Publicada();
        AceiteDoTermoDeConfidencialidade aceite = AceiteDoTermoDeConfidencialidade.RegistrarNoUso(
            versao, TermosDeTeste.Autor, [concessao.Id], TermosDeTeste.PublicadoEm);
        _termos.ListarAceitesDaConcessaoAsync(concessao.Id, Arg.Any<CancellationToken>()).Returns([aceite]);
        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterAsync(concessao);
        EventoDaTrilhaDto evento = trilha.Value!.Single(e => e.Tipo.Codigo == "ACEITE_DO_TERMO_NO_USO");
        evento.Autor!.ContaId.Should().Be(TermosDeTeste.Autor.ContaId);
        evento.Detalhe.Should().Be($"Versão {versao.Numero}, resumo {versao.Resumo}.");
    }

    private Task<Result<IReadOnlyList<EventoDaTrilhaDto>>> ObterInexistenteAsync(IVerificadorDeAcesso verificador) =>
        ObterTrilhaDaConcessaoQueryHandler.Handle(
            new ObterTrilhaDaConcessaoQuery(Guid.CreateVersion7()), _concessoes, Trilha(), verificador, CancellationToken.None);

    private void ConferirTrilhaNaoMontada()
    {
        _providencias.ReceivedCalls().Should().BeEmpty();
        _revisoes.ReceivedCalls().Should().BeEmpty();
        _termos.ReceivedCalls().Should().BeEmpty();
    }

    private Task<Result<IReadOnlyList<EventoDaTrilhaDto>>> ObterAsync(Concessao concessao, IVerificadorDeAcesso? verificador = null)
    {
        _concessoes.ObterComPerfilAsync(concessao.Id, Arg.Any<CancellationToken>()).Returns(new ConcessaoComPerfil(concessao, NomeDoPerfil.Reidratar(CenarioDaProvidencia.PerfilNome), 1));

        return ObterTrilhaDaConcessaoQueryHandler.Handle(
            new ObterTrilhaDaConcessaoQuery(concessao.Id), _concessoes, Trilha(), verificador ?? new VerificadorDeTeste("diogo.souza", [Administrar]), CancellationToken.None);
    }

    private TrilhaDaConcessao Trilha() =>
        new(_revisoes, _revisoesDasConcessoes, _providencias, [_origem], new CenarioDaGovernancaDaVersao.RelogioFixo(ProvidenciaBuilder.Agora.AddHours(1)), _termos);
}

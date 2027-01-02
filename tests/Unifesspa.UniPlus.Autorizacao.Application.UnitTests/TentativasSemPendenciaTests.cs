namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.Queries.Instalacoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>As tentativas sem pendência decididas de novo na leitura, com cada uma exibida registrada (ADR-0153).</summary>
public sealed class TentativasSemPendenciaTests
{
    private const string Administrar = "autorizacao:concessoes:administrar";
    private const string Consultar = "autorizacao:concessoes:consultar";

    private readonly IInstalacaoRepository _repositorio = Substitute.For<IInstalacaoRepository>();
    private readonly TentativaDeInstalacao[] _tentativas = [Tentativa(), Tentativa()];

    [Theory(DisplayName = "Cada tentativa exibida gera um registro, com o tipo de tentativa e o id dela")]
    [InlineData(Administrar)]
    [InlineData(Consultar)]
    public async Task Listar_ComPermissao_RegistraCadaTentativa(string permissao)
    {
        VerificadorDeTeste verificador = new("diogo.souza", [permissao]);
        ResponderCom(_tentativas);

        ListarTentativasSemPendenciaResult pagina = await ListarAsync(verificador);

        pagina.Items.Select(static t => t.Id).Should().Equal(_tentativas.Select(static t => t.Id));
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceTipo, r.ResourceId)).Should().Equal(
            _tentativas.Select(t => (permissao, true, "tentativa-de-instalacao", (Guid?)t.Id)));
    }

    [Fact(DisplayName = "Sem permissão, o banco não é lido, a página sai vazia sem continuação e as duas recusas são gravadas")]
    public async Task Listar_SemPermissao_NaoLeOBancoERegistraAsDuasRecusas()
    {
        VerificadorDeTeste verificador = new("leandro.viana", []);
        ResponderCom(_tentativas);

        ListarTentativasSemPendenciaResult pagina = await ListarAsync(verificador);

        (pagina.Items.Count, pagina.Anterior, pagina.Proximo).Should().Be((0, ((string, Guid)?)null, ((string, Guid)?)null));
        _repositorio.ReceivedCalls().Should().BeEmpty();
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceTipo, r.ResourceId)).Should().Equal(
            (Administrar, false, "instalacao", null), (Consultar, false, "instalacao", null));
    }

    [Fact(DisplayName = "A página vazia de quem tem a permissão não grava nada")]
    public async Task Listar_PaginaVazia_NaoRegistra()
    {
        VerificadorDeTeste verificador = new("diogo.souza", [Administrar]);
        ResponderCom([]);

        (await ListarAsync(verificador)).Items.Should().BeEmpty();

        verificador.Gravados.Should().BeEmpty();
    }

    [Theory(DisplayName = "Se o registro das tentativas ou a recusa não podem ser gravados, a falha sobe")]
    [InlineData(Administrar)]
    [InlineData("autorizacao:providencias:solicitar")]
    public async Task Listar_FalhaNoRegistro_PropagaExcecao(string permissao)
    {
        InvalidOperationException falha = new("registro indisponível");
        VerificadorDeTeste verificador = new("diogo.souza", [permissao]) { FalhaAoRegistrar = falha };
        ResponderCom(_tentativas);

        Func<Task> acao = () => ListarAsync(verificador);

        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
    }

    private static TentativaDeInstalacao Tentativa() =>
        TentativaDeInstalacao.Registrar(
            null, new Identidade(ProvidenciaBuilder.Emissor, "manoel.aparicio"), ResultadoDaTentativaDeInstalacao.CodigoErrado,
            ProvidenciaBuilder.Agora);

    private void ResponderCom(IReadOnlyList<TentativaDeInstalacao> tentativas) =>
        _repositorio.ListarTentativasSemPendenciaAsync(default, default, default, default, default)
            .ReturnsForAnyArgs((tentativas, ("anterior", Guid.Empty), ("proximo", Guid.Empty)));

    private Task<ListarTentativasSemPendenciaResult> ListarAsync(VerificadorDeTeste verificador) =>
        ListarTentativasSemPendenciaQueryHandler.Handle(
            new ListarTentativasSemPendenciaQuery(null, null, 20, PaginationDirection.Next), _repositorio, verificador, CancellationToken.None);
}

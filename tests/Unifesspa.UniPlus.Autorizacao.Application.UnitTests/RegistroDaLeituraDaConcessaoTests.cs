namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Apoio;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;

public sealed class RegistroDaLeituraDaConcessaoTests
{
    private const string Administrar = "autorizacao:concessoes:administrar";
    private const string Consultar = "autorizacao:concessoes:consultar";
    private readonly IConcessaoRepository _repository = Substitute.For<IConcessaoRepository>();
    private readonly TimeProvider _relogio = new CenarioDaGovernancaDaVersao.RelogioFixo(Agora);
    private readonly ConcessaoComPerfil[] _itens = [CriarItem(), CriarItem(), CriarItem()];
    private static ListarConcessoesQuery Query => new(null, null, null, null, null, null, null, 20, PaginationDirection.Next);

    public RegistroDaLeituraDaConcessaoTests()
    {
        _repository.ListarPaginadoAsync(default!, default, default, default, default, default).ReturnsForAnyArgs((_itens, null, null));
        _repository.ObterComPerfilAsync(_itens[0].Id, Arg.Any<CancellationToken>()).Returns(_itens[0]);
    }

    [Theory]
    [InlineData(true, Administrar)]
    [InlineData(false, Consultar)]
    public async Task Listar_VariosItens_RegistraCadaIdPelaPermissaoAplicavel(bool administra, string permissao)
    {
        VerificadorDeTeste verificador = new("pessoa.teste", administra ? [Administrar, Consultar] : [Consultar]);
        ListarConcessoesResult resultado = await ListarConcessoesQueryHandler.Handle(Query, _repository, verificador, _relogio, CancellationToken.None);

        resultado.Items.Should().HaveCount(_itens.Length);
        IReadOnlyCollection<RegistroDecisaoAcesso> registros = verificador.Gravados.Should().ContainSingle().Subject;
        registros.Select(static r => r.ResourceId).Should().BeEquivalentTo(_itens.Select(static i => (Guid?)i.Id));
        registros.Should().OnlyContain(r => r.Permissao == permissao && r.ResourceTipo == "concessao");
    }

    [Fact]
    public async Task Listar_VariosItensSemDecisaoPermitida_NaoDevolveItens()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", []);
        ListarConcessoesResult resultado = await ListarConcessoesQueryHandler.Handle(Query, _repository, verificador, _relogio, CancellationToken.None);

        resultado.Items.Should().BeEmpty();
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceId)).Should().Equal(
            (Administrar, false, null), (Consultar, false, null));
    }

    [Fact]
    public async Task Obter_SemDecisaoPermitida_FalhaSemDado()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", []);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(_itens[0].Id), _repository, verificador, _relogio, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Value.Should().BeNull();
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceId)).Should().Equal(
            (Administrar, false, _itens[0].Id), (Consultar, false, _itens[0].Id));
    }

    [Fact]
    public async Task Listar_FalhaNoRegistro_PropagaExcecao()
    {
        InvalidOperationException falha = new("registro indisponível");
        VerificadorDeTeste verificador = new("pessoa.teste", [Administrar]) { FalhaAoRegistrar = falha };

        Func<Task> acao = async () => await ListarConcessoesQueryHandler.Handle(Query, _repository, verificador, _relogio, CancellationToken.None);
        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
        verificador.Gravados.Should().BeEmpty();
    }

    [Fact]
    public async Task Obter_FalhaNoRegistro_PropagaExcecao()
    {
        InvalidOperationException falha = new("registro indisponível");
        VerificadorDeTeste verificador = new("pessoa.teste", [Administrar]) { FalhaAoRegistrar = falha };

        Func<Task> acao = async () => await ObterConcessaoQueryHandler.Handle(new(_itens[0].Id), _repository, verificador, _relogio, CancellationToken.None);
        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
        verificador.Gravados.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_FalhaAoGravarARecusa_PropagaExcecao()
    {
        InvalidOperationException falha = new("registro indisponível");
        VerificadorDeTeste verificador = new("pessoa.teste", []) { FalhaAoRegistrar = falha };

        Func<Task> acao = async () => await ListarConcessoesQueryHandler.Handle(Query, _repository, verificador, _relogio, CancellationToken.None);

        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
        _repository.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Obter_FalhaAoGravarARecusa_PropagaExcecao()
    {
        InvalidOperationException falha = new("registro indisponível");
        VerificadorDeTeste verificador = new("pessoa.teste", []) { FalhaAoRegistrar = falha };

        Func<Task> acao = async () => await ObterConcessaoQueryHandler.Handle(new(_itens[0].Id), _repository, verificador, _relogio, CancellationToken.None);

        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
    }

    private static ConcessaoComPerfil CriarItem() =>
        new(ConcessaoBuilder.DoPerfil(PerfilComum(), Catalogo).Construir(), NomeDoPerfil.Reidratar("Perfil de teste"), 1);
}

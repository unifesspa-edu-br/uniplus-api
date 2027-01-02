namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Apoio;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;

public sealed class LeituraDaConcessaoTests
{
    private const string Administrar = "autorizacao:concessoes:administrar";
    private const string Consultar = "autorizacao:concessoes:consultar";
    private readonly IConcessaoRepository _repository = Substitute.For<IConcessaoRepository>();
    private readonly ConcessaoComPerfil _item = new(ConcessaoBuilder.DoPerfil(PerfilComum(), Catalogo).Construir(), NomeDoPerfil.Reidratar("Perfil de teste"), 1);
    private readonly TimeProvider _relogio = new CenarioDaGovernancaDaVersao.RelogioFixo(Agora);

    public LeituraDaConcessaoTests()
    {
        _repository.ObterComPerfilAsync(_item.Id, Arg.Any<CancellationToken>()).Returns(_item);
        _repository.ListarPaginadoAsync(default!, default, default, default, default, default).ReturnsForAnyArgs(([_item], null, null));
    }

    [Theory]
    [InlineData(Administrar, true)]
    [InlineData(Consultar, false)]
    public async Task Obter_PermissaoDeLeitura_RegistraECondicionaEmail(string permissao, bool comEmail)
    {
        VerificadorDeTeste verificador = new("pessoa.teste", [permissao]);

        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(_item.Id), _repository, verificador, _relogio, CancellationToken.None);

        resultado.Value!.EmailDoBeneficiario.Should().Be(comEmail ? _item.Concessao.BeneficiarioEmail : null);
        RegistroDecisaoAcesso registro = verificador.Gravados.Single().Single();
        (registro.Permissao, registro.ResourceTipo, registro.ResourceId).Should().Be((permissao, "concessao", (Guid?)_item.Id));
    }

    [Theory]
    [InlineData(Administrar, true)]
    [InlineData(Consultar, false)]
    public async Task Listar_PermissaoDeLeitura_RegistraECondicionaEmail(string permissao, bool comEmail)
    {
        VerificadorDeTeste verificador = new("pessoa.teste", [permissao]);
        ListarConcessoesQuery query = new(null, null, null, null, null, null, null, 20, PaginationDirection.Next);

        ListarConcessoesResult resultado = await ListarConcessoesQueryHandler.Handle(query, _repository, verificador, _relogio, CancellationToken.None);

        resultado.Items.Should().ContainSingle().Which.EmailDoBeneficiario.Should().Be(comEmail ? _item.Concessao.BeneficiarioEmail : null);
        RegistroDecisaoAcesso registro = verificador.Gravados.Single().Single();
        (registro.Permissao, registro.ResourceTipo, registro.ResourceId).Should().Be((permissao, "concessao", (Guid?)_item.Id));
    }

    [Fact]
    public async Task Obter_ComAmbasPermissoes_PrefereAdministrar()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", [Administrar, Consultar]);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(_item.Id), _repository, verificador, _relogio, CancellationToken.None);
        resultado.Value!.EmailDoBeneficiario.Should().Be(_item.Concessao.BeneficiarioEmail);
        verificador.Gravados.Single().Single().Permissao.Should().Be(Administrar);
    }

    [Fact]
    public async Task Obter_LeituraNegada_NaoExpoeERegistraAsDuasRecusasDaConcessao()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", []);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(_item.Id), _repository, verificador, _relogio, CancellationToken.None);

        resultado.Error!.Code.Should().Be(ConcessaoErrorCodes.NaoEncontrada);
        Recusas(verificador).Should().Equal((Administrar, false, _item.Id), (Consultar, false, _item.Id));
    }

    [Fact]
    public async Task Obter_InexistenteSemPermissao_RegistraAsDuasRecusasSemId()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", []);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(Guid.NewGuid()), _repository, verificador, _relogio, CancellationToken.None);

        resultado.Error!.Code.Should().Be(ConcessaoErrorCodes.NaoEncontrada);
        Recusas(verificador).Should().Equal((Administrar, false, null), (Consultar, false, null));
    }

    [Fact]
    public async Task Obter_Inexistente_NaoRegistra()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", [Administrar]);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(Guid.NewGuid()), _repository, verificador, _relogio, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        verificador.Gravados.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Listar_LeituraNegada_NaoLeOBancoERegistraAsDuasRecusas(int itensNoBanco)
    {
        VerificadorDeTeste verificador = new("pessoa.teste", []);
        ListarConcessoesQuery query = new(null, null, null, null, null, null, null, 20, PaginationDirection.Next);
        _repository.ListarPaginadoAsync(default!, default, default, default, default, default)
            .ReturnsForAnyArgs(([.. Enumerable.Repeat(_item, itensNoBanco)], ("anterior", Guid.NewGuid()), ("proximo", Guid.NewGuid())));

        ListarConcessoesResult resultado = await ListarConcessoesQueryHandler.Handle(query, _repository, verificador, _relogio, CancellationToken.None);

        (resultado.Items.Count, resultado.Anterior, resultado.Proximo).Should().Be((0, ((string, Guid)?)null, ((string, Guid)?)null));
        _repository.ReceivedCalls().Should().BeEmpty();
        Recusas(verificador).Should().Equal((Administrar, false, null), (Consultar, false, null));
    }

    [Fact]
    public async Task Obter_InexistenteSoComAAlternativa_NaoGravaRecusa()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", [Consultar]);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(Guid.NewGuid()), _repository, verificador, _relogio, CancellationToken.None);

        resultado.Error!.Code.Should().Be(ConcessaoErrorCodes.NaoEncontrada);
        verificador.Gravados.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_SoComAAlternativa_GravaUmRegistroPermitidoENenhumaRecusa()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", [Consultar]);
        ListarConcessoesQuery query = new(null, null, null, null, null, null, null, 20, PaginationDirection.Next);

        await ListarConcessoesQueryHandler.Handle(query, _repository, verificador, _relogio, CancellationToken.None);

        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceId)).Should().Equal(
            (Consultar, true, _item.Id));
    }

    private static IEnumerable<(string Permissao, bool Permitido, Guid? ResourceId)> Recusas(VerificadorDeTeste verificador) =>
        verificador.Gravados.Should().ContainSingle().Subject.Select(static r => (r.Permissao, r.Permitido, r.ResourceId));
}

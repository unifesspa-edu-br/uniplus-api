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
    public async Task Obter_LeituraNegada_NaoExpoeNemRegistra()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", []);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(_item.Id), _repository, verificador, _relogio, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        verificador.Gravados.Should().BeEmpty();
    }

    [Fact]
    public async Task Obter_Inexistente_NaoRegistra()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", [Administrar]);
        Result<ConcessaoDto> resultado = await ObterConcessaoQueryHandler.Handle(new(Guid.NewGuid()), _repository, verificador, _relogio, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        verificador.Gravados.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_LeituraNegada_NaoExpõeItensNemCursores()
    {
        VerificadorDeTeste verificador = new("pessoa.teste", []);
        ListarConcessoesQuery query = new(null, null, null, null, null, null, null, 20, PaginationDirection.Next);
        _repository.ListarPaginadoAsync(default!, default, default, default, default, default)
            .ReturnsForAnyArgs(([_item], ("anterior", Guid.NewGuid()), ("proximo", Guid.NewGuid())));
        ListarConcessoesResult resultado = await ListarConcessoesQueryHandler.Handle(query, _repository, verificador, _relogio, CancellationToken.None);
        resultado.Items.Should().BeEmpty();
        resultado.Anterior.Should().BeNull();
        resultado.Proximo.Should().BeNull();
        verificador.Gravados.Should().BeEmpty();
    }
}

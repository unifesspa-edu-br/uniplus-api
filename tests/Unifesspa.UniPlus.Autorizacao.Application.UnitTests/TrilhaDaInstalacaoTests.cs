namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Instalacoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A trilha da instalação decidida de novo na leitura, com o acesso e a recusa registrados (ADR-0153).</summary>
public sealed class TrilhaDaInstalacaoTests
{
    private const string Administrar = "autorizacao:concessoes:administrar";
    private const string Consultar = "autorizacao:concessoes:consultar";

    private static readonly Guid Instalacao = Guid.CreateVersion7();

    private readonly IEventosDaOrigem _origem = Substitute.For<IEventosDaOrigem>();

    public TrilhaDaInstalacaoTests()
    {
        _origem.Tipo.Returns(TipoDeOrigem.Instalacao);
        _origem.ObterAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((IReadOnlyList<EventoDaTrilhaDto>?)null);
        _origem.ObterAsync(Instalacao, Arg.Any<CancellationToken>()).Returns([EventoDaInstalacao()]);
    }

    [Theory(DisplayName = "Quem administra ou quem consulta concessões lê a trilha, e a instalação lida é registrada")]
    [InlineData(Administrar)]
    [InlineData(Consultar)]
    public async Task Obter_ComPermissao_RegistraAInstalacao(string permissao)
    {
        VerificadorDeTeste verificador = new("diogo.souza", [permissao]);

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterAsync(verificador, Instalacao);

        trilha.Value.Should().ContainSingle();
        verificador.Gravados.Should().ContainSingle().Which.Select(static r => (r.Permissao, r.Permitido, r.ResourceTipo, r.ResourceId)).Should().Equal(
            (permissao, true, "instalacao", Instalacao));
    }

    [Fact(DisplayName = "Sem permissão, nenhum evento sai e as duas recusas são gravadas com o id da instalação")]
    public async Task Obter_SemPermissao_RegistraAsDuasRecusas()
    {
        VerificadorDeTeste verificador = new("leandro.viana", []);

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterAsync(verificador, Instalacao);

        (trilha.Value, trilha.Error!.Code).Should().Be(((IReadOnlyList<EventoDaTrilhaDto>?)null, InstalacaoErrorCodes.NaoEncontrada));
        Recusas(verificador).Should().Equal((Administrar, false, "instalacao", Instalacao), (Consultar, false, "instalacao", Instalacao));
    }

    [Fact(DisplayName = "A instalação inexistente pedida sem permissão grava as duas recusas sem id")]
    public async Task Obter_InexistenteSemPermissao_RegistraAsDuasRecusasSemId()
    {
        VerificadorDeTeste verificador = new("leandro.viana", []);

        (await ObterAsync(verificador, Guid.CreateVersion7())).Error!.Code.Should().Be(InstalacaoErrorCodes.NaoEncontrada);

        Recusas(verificador).Should().Equal((Administrar, false, "instalacao", null), (Consultar, false, "instalacao", null));
    }

    [Fact(DisplayName = "A instalação inexistente pedida com permissão responde não encontrada, sem registro")]
    public async Task Obter_InexistenteComPermissao_NaoRegistra()
    {
        VerificadorDeTeste verificador = new("diogo.souza", [Administrar]);

        (await ObterAsync(verificador, Guid.CreateVersion7())).Error!.Code.Should().Be(InstalacaoErrorCodes.NaoEncontrada);

        verificador.Gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com o termo de confidencialidade pendente, a trilha responde com o erro do aceite")]
    public async Task Obter_AceitePendente_DevolveErroCompartilhado()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, chamada.ArgAt<PermissionRequirement>(0))));

        Result<IReadOnlyList<EventoDaTrilhaDto>> trilha = await ObterAsync(verificador, Instalacao);

        trilha.Error!.Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
    }

    [Theory(DisplayName = "Se o registro da instalação ou a recusa não podem ser gravados, a falha sobe")]
    [InlineData(Administrar)]
    [InlineData("autorizacao:providencias:solicitar")]
    public async Task Obter_FalhaNoRegistro_PropagaExcecao(string permissao)
    {
        InvalidOperationException falha = new("registro indisponível");
        VerificadorDeTeste verificador = new("diogo.souza", [permissao]) { FalhaAoRegistrar = falha };

        Func<Task> acao = () => ObterAsync(verificador, Instalacao);

        (await acao.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
    }

    private static EventoDaTrilhaDto EventoDaInstalacao() =>
        EventoDaTrilhaDto.DaPessoa(
            TipoDoEventoDoHistoricoDaConcessao.InstalacaoIniciada,
            ProvidenciaBuilder.Agora,
            new IdentidadeDto(ProvidenciaBuilder.Emissor, "paulo.conceicao"),
            null);

    private static IEnumerable<(string Permissao, bool Permitido, string ResourceTipo, Guid? ResourceId)> Recusas(VerificadorDeTeste verificador) =>
        verificador.Gravados.Should().ContainSingle().Subject.Select(static r => (r.Permissao, r.Permitido, r.ResourceTipo, r.ResourceId));

    private Task<Result<IReadOnlyList<EventoDaTrilhaDto>>> ObterAsync(IVerificadorDeAcesso verificador, Guid id) =>
        ObterTrilhaDaInstalacaoQueryHandler.Handle(new(id), [_origem], verificador, CancellationToken.None);
}

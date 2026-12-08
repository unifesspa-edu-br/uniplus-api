namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.CatalogoDeProtecaoDeTeste;

/// <summary>O que aguarda a proteção de dados, visto por quem aprova e por quem mantém cada cadastro (ADR-0153).</summary>
public sealed class ListarProtecaoDoCatalogoQueryHandlerTests
{
    private readonly ITipoDocumentoRepository _tipos = Substitute.For<ITipoDocumentoRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();

    public ListarProtecaoDoCatalogoQueryHandlerTests()
    {
        TipoDocumento solicitado = NovoTipo();
        solicitado.SolicitarAprovacaoDaProtecao(Isabella, Agora);
        _tipos.ListarSemProtecaoAprovadaAsync(Arg.Any<CancellationToken>()).Returns([solicitado, NovoTipo("COMPROVANTE_RESIDENCIA", "Comprovante de residência")]);
        _dados.ListarSemProtecaoAprovadaAsync(Arg.Any<CancellationToken>()).Returns([NovoDado()]);
    }

    [Fact(DisplayName = "Quem aprova vê os dois cadastros, cada item com a situação dele")]
    public async Task Aprovador_VeOsDoisCadastros()
    {
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarAsync(null, PermissaoConfiguracao.ProtecaoDoCatalogoAprovar);

        resultado.Value!.Select(static i => (i.Tipo, i.Codigo, i.Aprovacao.Situacao.Codigo)).Should().Equal(
            ("TIPO_DOCUMENTO", "LAUDO_MEDICO_COMPLEMENTAR", "SOLICITADA"),
            ("TIPO_DOCUMENTO", "COMPROVANTE_RESIDENCIA", "PENDENTE"),
            ("DADO_DO_CANDIDATO", "TEM_RENDA", "PENDENTE"));
    }

    [Fact(DisplayName = "A fila devolve a situação da aprovação com código e rótulo")]
    public async Task Fila_DevolveSituacaoComCodigoERotulo()
    {
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado =
            await ListarAsync("PENDENTE", PermissaoConfiguracao.ProtecaoDoCatalogoAprovar);
        JsonElement aprovacao = JsonSerializer.SerializeToElement(resultado.Value![0].Aprovacao, JsonSerializerOptions.Web);
        JsonElement situacao = aprovacao.GetProperty("situacao");

        situacao.ValueKind.Should().Be(JsonValueKind.Object);
        situacao.GetProperty("codigo").GetString().Should().Be("PENDENTE");
        situacao.GetProperty("rotulo").GetString().Should().Be("Pendente");
    }

    [Fact(DisplayName = "Quem só mantém os dados não vê os tipos de documento")]
    public async Task MantenedorDeDados_VeSoOsDados()
    {
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarAsync(null, PermissaoConfiguracao.DadosCandidatoManter);

        resultado.Value!.Should().ContainSingle().Which.Tipo.Should().Be("DADO_DO_CANDIDATO");
        await _tipos.DidNotReceive().ListarSemProtecaoAprovadaAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O filtro por situação restringe a lista")]
    public async Task FiltraPorSituacao()
    {
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarAsync("SOLICITADA", PermissaoConfiguracao.ProtecaoDoCatalogoAprovar);

        resultado.Value!.Should().ContainSingle().Which.Codigo.Should().Be("LAUDO_MEDICO_COMPLEMENTAR");
    }

    [Fact]
    public async Task FiltraPorSituacao_Devolvida_LeOItem()
    {
        TipoDocumento devolvido = NovoTipo();
        devolvido.SolicitarAprovacaoDaProtecao(Isabella, Agora);
        devolvido.DevolverProtecao("Corrija o item.", Isabella, Agora);
        _tipos.ListarSemProtecaoAprovadaAsync(Arg.Any<CancellationToken>()).Returns([devolvido, NovoTipo()]);
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarAsync("DEVOLVIDA", PermissaoConfiguracao.ProtecaoDoCatalogoAprovar);
        resultado.Value!.Should().ContainSingle().Which.Aprovacao.Situacao.Codigo.Should().Be("DEVOLVIDA");
    }

    [Theory(DisplayName = "A situação aprovada ou desconhecida não é filtro")]
    [InlineData("APROVADA")]
    [InlineData("QUALQUER")]
    [InlineData("REPROVADA")]
    public async Task SituacaoInvalida_Recusa(string situacao)
    {
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarAsync(situacao, PermissaoConfiguracao.ProtecaoDoCatalogoAprovar);

        resultado.Errors.Should().ContainSingle(e => e.Field == "situacao").Which.Error.Code.Should().Be(ProtecaoDoCatalogoErrorCodes.SituacaoInvalida);
    }

    [Fact(DisplayName = "Sem nenhuma das três permissões a consulta é recusada")]
    public async Task SemPermissao_Recusa()
    {
        Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>> resultado = await ListarAsync(null, PermissaoConfiguracao.CursosManter);

        resultado.Error!.Code.Should().Be(ProtecaoDoCatalogoErrorCodes.SemPermissaoNoCatalogo);
    }

    private Task<Result<IReadOnlyList<ItemDaProtecaoDoCatalogoDto>>> ListarAsync(string? situacao, params PermissaoConfiguracao[] permissoes) =>
        ListarProtecaoDoCatalogoQueryHandler.Handle(
            new ListarProtecaoDoCatalogoQuery(situacao), _tipos, _dados, VerificadorCom(permissoes), CancellationToken.None);
}

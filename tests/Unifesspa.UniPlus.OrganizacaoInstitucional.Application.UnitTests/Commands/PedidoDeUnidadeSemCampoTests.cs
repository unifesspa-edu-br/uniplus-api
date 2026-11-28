namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Unidades;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Errors;

/// <summary>
/// O pedido de criação e o de atualização da Unidade, lidos do corpo JSON: o campo que o contrato publica como obrigatório
/// continua recusado quando ausente, com o código de sempre, e o campo que o contrato não exige continua aceito ausente,
/// com o mesmo resultado de enviá-lo nulo.
/// </summary>
public sealed class PedidoDeUnidadeSemCampoTests
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web);

    private readonly CadastroDeUnidadeSimulado _cadastro = new();

    public static TheoryData<string, string> CamposRecusados => new()
    {
        { "nome", UnidadeErrorCodes.NomeObrigatorio },
        { "slug", UnidadeErrorCodes.SlugObrigatorio },
        { "sigla", UnidadeErrorCodes.SiglaObrigatoria },
        { "codigo", UnidadeErrorCodes.CodigoObrigatorio },
        { "tipo", UnidadeErrorCodes.TipoInvalido },
    };

    public static TheoryData<string> CamposAceitos => new() { "alias", "unidadeSuperiorId", "vigenciaFim" };

    [Theory(DisplayName = "Criar sem o campo que o contrato exige recusa com o código de domínio de sempre")]
    [MemberData(nameof(CamposRecusados))]
    public async Task Criar_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string campo, string codigo)
    {
        CriarUnidadeCommand command = Ler<CriarUnidadeCommand>(CorpoDaCriacao(), campo);

        Result<Unidade> resultado = await _cadastro.Conferencia.ConferirNovaAsync(command, CancellationToken.None);

        resultado.Errors.Should().ContainSingle(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "Atualizar sem o campo que o contrato exige recusa com o código de domínio de sempre")]
    [MemberData(nameof(CamposRecusados))]
    public async Task Atualizar_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string campo, string codigo)
    {
        AtualizarUnidadeCommand command = Ler<AtualizarUnidadeCommand>(CorpoDaAtualizacao(Guid.NewGuid()), campo);

        Result<Unidade> resultado = await _cadastro.Conferencia.ConferirAtualizacaoAsync(command, CancellationToken.None);

        resultado.Errors.Should().ContainSingle(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "Criar sem o campo que o contrato não exige é aceito e igual a enviá-lo nulo")]
    [MemberData(nameof(CamposAceitos))]
    public async Task Criar_SemCampoOpcional_ContinuaAceito(string campo)
    {
        CriarUnidadeCommand semCampo = Ler<CriarUnidadeCommand>(CorpoDaCriacao(), campo);
        CriarUnidadeCommand comNulo = Ler<CriarUnidadeCommand>(ComNulo(CorpoDaCriacao(), campo), ausente: null);

        Result<Unidade> resultado = await _cadastro.Conferencia.ConferirNovaAsync(semCampo, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        semCampo.Should().Be(comNulo);
    }

    [Theory(DisplayName = "Atualizar sem o campo que o contrato não exige é aceito e igual a enviá-lo nulo")]
    [MemberData(nameof(CamposAceitos))]
    public async Task Atualizar_SemCampoOpcional_ContinuaAceito(string campo)
    {
        Guid id = _cadastro.UnidadeCadastrada().Id;
        AtualizarUnidadeCommand semCampo = Ler<AtualizarUnidadeCommand>(CorpoDaAtualizacao(id), campo);
        AtualizarUnidadeCommand comNulo = Ler<AtualizarUnidadeCommand>(ComNulo(CorpoDaAtualizacao(id), campo), ausente: null);

        Result<Unidade> resultado = await _cadastro.Conferencia.ConferirAtualizacaoAsync(semCampo, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        semCampo.Should().Be(comNulo);
    }

    private static JsonObject CorpoDaCriacao() => new()
    {
        ["nome"] = "Centro de Processos Seletivos",
        ["slug"] = "ceps",
        ["sigla"] = "CEPS",
        ["codigo"] = "0001",
        ["tipo"] = "CENTRO",
        ["unidadeAcademica"] = false,
        ["vigenciaInicio"] = "2026-01-01",
    };

    private static JsonObject CorpoDaAtualizacao(Guid id) => new()
    {
        ["id"] = id,
        ["nome"] = "Centro de Processos Seletivos",
        ["slug"] = "ceps",
        ["sigla"] = "CEPS",
        ["codigo"] = "0001",
        ["tipo"] = "CENTRO",
        ["unidadeAcademica"] = false,
    };

    private static JsonObject ComNulo(JsonObject corpo, string campo)
    {
        corpo[campo] = null;
        return corpo;
    }

    private static TPedido Ler<TPedido>(JsonObject corpo, string? ausente)
    {
        if (ausente is not null)
        {
            corpo.Remove(ausente);
        }

        return corpo.Deserialize<TPedido>(Opcoes)!;
    }
}

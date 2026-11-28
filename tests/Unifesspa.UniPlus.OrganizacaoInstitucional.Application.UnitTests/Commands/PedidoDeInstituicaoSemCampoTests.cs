namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Instituicoes;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Errors;

/// <summary>
/// O pedido de criação e o de atualização da Instituição, lidos do corpo JSON: o campo que o contrato publica como
/// obrigatório continua recusado quando ausente, com o código de sempre, e o campo que o contrato não exige continua aceito
/// ausente, com o mesmo resultado de enviá-lo nulo.
/// </summary>
public sealed class PedidoDeInstituicaoSemCampoTests
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Agora = new(2026, 6, 22, 17, 10, 0, TimeSpan.Zero);

    public static TheoryData<string, string> CamposRecusados => new()
    {
        { "codigoEmec", InstituicaoErrorCodes.CodigoEmecObrigatorio },
        { "nome", InstituicaoErrorCodes.NomeObrigatorio },
        { "sigla", InstituicaoErrorCodes.SiglaObrigatoria },
        { "organizacaoAcademica", InstituicaoErrorCodes.OrganizacaoAcademicaObrigatoria },
        { "categoriaAdministrativa", InstituicaoErrorCodes.CategoriaAdministrativaObrigatoria },
    };

    public static TheoryData<string> CamposAceitos => new()
    {
        "cnpj", "mantenedora", "codigoMantenedoraEmec", "situacao", "atoCredenciamento", "atoRecredenciamento",
        "conceitoInstitucional", "igc", "website", "endereco", "cidadeCodigoIbge", "cidadeNome", "cidadeUf", "unidadeRaizId",
    };

    [Theory(DisplayName = "Criar sem o campo que o contrato exige recusa com o código de domínio de sempre")]
    [MemberData(nameof(CamposRecusados))]
    public void Criar_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string campo, string codigo)
    {
        CriarInstituicaoCommand command = Ler<CriarInstituicaoCommand>(CorpoDaCriacao(), campo);

        (Result validacao, _) = PrevalidacaoDaInstituicao.Executar(command, Agora);

        validacao.Errors.Should().ContainSingle(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "Atualizar sem o campo que o contrato exige recusa com o código de domínio de sempre")]
    [MemberData(nameof(CamposRecusados))]
    public void Atualizar_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string campo, string codigo)
    {
        AtualizarInstituicaoCommand command = Ler<AtualizarInstituicaoCommand>(CorpoDaAtualizacao(Guid.NewGuid()), campo);

        (Result validacao, _) = PrevalidacaoDaInstituicao.Executar(command, Agora);

        validacao.Errors.Should().ContainSingle(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Theory(DisplayName = "Criar sem o campo que o contrato não exige é aceito e igual a enviá-lo nulo")]
    [MemberData(nameof(CamposAceitos))]
    public void Criar_SemCampoOpcional_ContinuaAceito(string campo)
    {
        CriarInstituicaoCommand semCampo = Ler<CriarInstituicaoCommand>(CorpoDaCriacao(), campo);
        CriarInstituicaoCommand comNulo = Ler<CriarInstituicaoCommand>(ComNulo(CorpoDaCriacao(), campo), ausente: null);

        (Result validacao, _) = PrevalidacaoDaInstituicao.Executar(semCampo, Agora);

        validacao.IsSuccess.Should().BeTrue();
        semCampo.Should().Be(comNulo);
    }

    [Theory(DisplayName = "Atualizar sem o campo que o contrato não exige é aceito e igual a enviá-lo nulo")]
    [MemberData(nameof(CamposAceitos))]
    public void Atualizar_SemCampoOpcional_ContinuaAceito(string campo)
    {
        Guid id = Guid.NewGuid();
        AtualizarInstituicaoCommand semCampo = Ler<AtualizarInstituicaoCommand>(CorpoDaAtualizacao(id), campo);
        AtualizarInstituicaoCommand comNulo = Ler<AtualizarInstituicaoCommand>(ComNulo(CorpoDaAtualizacao(id), campo), ausente: null);

        (Result validacao, _) = PrevalidacaoDaInstituicao.Executar(semCampo, Agora);

        validacao.IsSuccess.Should().BeTrue();
        semCampo.Should().Be(comNulo);
    }

    private static JsonObject CorpoDaCriacao() => new()
    {
        ["codigoEmec"] = "3990",
        ["nome"] = "Universidade Federal do Sul e Sudeste do Pará",
        ["sigla"] = "Unifesspa",
        ["organizacaoAcademica"] = "Universidade",
        ["categoriaAdministrativa"] = "Pública Federal",
    };

    private static JsonObject CorpoDaAtualizacao(Guid id)
    {
        JsonObject corpo = CorpoDaCriacao();
        corpo["id"] = id;
        return corpo;
    }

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

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Quando a etapa declara uma unidade para cuidar das bancas, diferente da que conduz a fase, é nela que se decidem a consulta do
/// cadastro e a revelação do CPF: a permissão na unidade da fase não alcança nenhuma das duas.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class RevelacaoDoCpfNaUnidadeDasBancasEndpointTests(CascadingFixture fixture)
{
    private const string TipoDoCadastro = "cadastro-da-banca-aberto";
    private const string CampoNaoEncontrado = "uniplus.selecao.inscricao.campo_nao_encontrado";
    private const string CadastroNaoEncontrado = "uniplus.selecao.avaliacao.nao_encontrada";
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private static readonly Guid DaFase = UnidadesDeTeste.Ceps.OrigemId;
    private static readonly Guid DasBancas = UnidadesDeTeste.Cga.OrigemId;
    private static readonly string Avaliar = PermissaoSelecao.AvaliacoesAvaliar.Codigo;
    private static readonly string Consultar = PermissaoSelecao.AvaliacoesConsultar.Codigo;
    private static readonly string Revelar = PermissaoSelecao.DadosIdentificadoresRevelar.Codigo;

    [Fact(DisplayName = "Quem tem as permissões na unidade das bancas abre o cadastro e recebe o CPF, e as duas decisões são registradas nessa unidade")]
    public async Task Revelar_PermissaoNaUnidadeDasBancas_DevolveOCpf()
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarAsync(fixture);
        Guid cadastro = await NovoComAPessoaAsync(cenario);
        await DeclararUnidadeDasBancasAsync(cenario.Leitura);
        await ConcederAsync(cenario.Leitura, DasBancas, Avaliar, Consultar, Revelar);

        (await PodeRevelarAsync(cenario.Leitura, cadastro)).Should().BeTrue();
        await ConferirQueRevelaAsync(cenario.Leitura, cadastro);

        UnidadesDasDecisoes(cenario.Leitura, Consultar).Distinct().Should().Equal(DasBancas);
        RegistroDecisaoAcesso revelacao = Decisoes(cenario.Leitura, Revelar).Should().ContainSingle().Subject;
        revelacao.Permitido.Should().BeTrue();
        revelacao.UnidadeProprietariaId.Should().Be(DasBancas);
        revelacao.EscopoUnidadeId.Should().Be(DasBancas);
    }

    [Fact(DisplayName = "Quem avalia pela unidade das bancas e só pode revelar na da fase abre o cadastro e recebe 404 ao pedir o CPF")]
    public async Task Revelar_PermissaoDeRevelarSoNaUnidadeDaFase_404()
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarAsync(fixture);
        Guid cadastro = await NovoComAPessoaAsync(cenario);
        await DeclararUnidadeDasBancasAsync(cenario.Leitura);
        await ConcederAsync(cenario.Leitura, DasBancas, Avaliar, Consultar);
        await ConcederAsync(cenario.Leitura, DaFase, Revelar);

        (await PodeRevelarAsync(cenario.Leitura, cadastro)).Should().BeFalse();
        await ConferirRecusaDaRevelacaoAsync(cenario.Leitura, cadastro, CampoNaoEncontrado);

        RegistroDecisaoAcesso revelacao = Decisoes(cenario.Leitura, Revelar).Should().ContainSingle().Subject;
        revelacao.Permitido.Should().BeFalse();
        revelacao.UnidadeProprietariaId.Should().Be(DasBancas);
    }

    [Fact(DisplayName = "Quem só pode consultar o cadastro na unidade da fase não o abre nem recebe o CPF, ainda que possa revelar na das bancas")]
    public async Task Revelar_PermissaoDeConsultarSoNaUnidadeDaFase_ComoCadastroInexistente()
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarAsync(fixture);
        Guid cadastro = await NovoComAPessoaAsync(cenario);
        await DeclararUnidadeDasBancasAsync(cenario.Leitura);
        await ConcederAsync(cenario.Leitura, DasBancas, Avaliar, Revelar);
        await ConcederAsync(cenario.Leitura, DaFase, Consultar);

        await ConferirQueNaoAbreNemRevelaAsync(cenario.Leitura, cadastro, CadastroNaoEncontrado);

        UnidadesDasDecisoes(cenario.Leitura, Consultar).Distinct().Should().Equal(DasBancas);
        Decisoes(cenario.Leitura, Revelar).Should().BeEmpty();
    }

    [Fact(DisplayName = "As permissões na unidade da fase valem até a etapa declarar a das bancas; depois, nem o cadastro abre nem o CPF é revelado")]
    public async Task Revelar_UnidadeDasBancasDeclaradaDepois_PermissaoNaDaFaseDeixaDeValer()
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarAsync(fixture);
        Guid cadastro = await NovoComAPessoaAsync(cenario);
        await ConcederAsync(cenario.Leitura, DaFase, Avaliar, Consultar, Revelar);
        (await PodeRevelarAsync(cenario.Leitura, cadastro)).Should().BeTrue();
        await ConferirQueRevelaAsync(cenario.Leitura, cadastro);

        await DeclararUnidadeDasBancasAsync(cenario.Leitura);

        await ConferirQueNaoAbreNemRevelaAsync(cenario.Leitura, cadastro, ProcessoNaoEncontrado);
        Decisoes(cenario.Leitura, Revelar).Should().ContainSingle("a revelação só foi decidida antes de a etapa declarar a unidade")
            .Which.UnidadeProprietariaId.Should().Be(DaFase);
    }

    // A etapa do cenário é a única do processo, e por isso é a que recebe a unidade declarada.
    private static Task DeclararUnidadeDasBancasAsync(LeituraPelaRotaDeTeste leitura) => ProcessoComUnidadeDasBancas
        .DeclararUnidadeDasBancasAsync(leitura.Cenario.Designacoes.Contexto, leitura.Cenario.ProcessoId, UnidadesDeTeste.Cga);

    private Task<Guid> ConcederAsync(LeituraPelaRotaDeTeste leitura, Guid unidade, params string[] permissoes) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, leitura.Pessoa.Conta, unidade, permissoes);

    /// <summary>Um cadastro com o CPF informado, que está com a pessoa designada à banca e ainda sem permissão alguma.</summary>
    private static async Task<Guid> NovoComAPessoaAsync(ArquivosDoCadastroDeTeste cenario)
    {
        CadastroComArquivos cadastro = await cenario.NovoAsync(
            await cenario.Leitura.Pessoa.DesignarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        await cenario.IdentificarAsync(cadastro);
        return cadastro.CadastroId;
    }

    private static async Task<bool> PodeRevelarAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro) =>
        (await leitura.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro), TipoDoCadastro)).GetProperty("podeRevelarCpf").GetBoolean();

    private static Task<HttpResponseMessage> RevelarAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro) =>
        leitura.Pessoa.EnviarAsync(leitura.Rota($"{LeituraPelaRotaDeTeste.Cadastro(cadastro)}/cpf/revelacao"), corpo: null, comChave: false);

    private static async Task ConferirQueRevelaAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        using HttpResponseMessage resposta = await RevelarAsync(leitura, cadastro);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("valor").GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Formatado);
    }

    private static async Task ConferirQueNaoAbreNemRevelaAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro, string codigo)
    {
        using HttpResponseMessage consulta = await leitura.ObterAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro));
        await ConferirRecusaAsync(consulta, codigo);
        await ConferirRecusaDaRevelacaoAsync(leitura, cadastro, codigo);
    }

    private static async Task ConferirRecusaDaRevelacaoAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro, string codigo)
    {
        using HttpResponseMessage resposta = await RevelarAsync(leitura, cadastro);
        await ConferirRecusaAsync(resposta, codigo);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string codigo)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        corpo.GetProperty("code").GetString().Should().Be(codigo);
        corpo.GetRawText().Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain(PersonasDeTeste.FernandaDrumond.Formatado);
    }

    private RegistroDecisaoAcesso[] Decisoes(LeituraPelaRotaDeTeste leitura, string permissao) =>
        [.. new DecisoesDeAcessoRegistradas(fixture).DoAtor(leitura.Pessoa.Conta).Where(registro => registro.Permissao == permissao)];

    private IEnumerable<Guid?> UnidadesDasDecisoes(LeituraPelaRotaDeTeste leitura, string permissao) =>
        Decisoes(leitura, permissao).Select(static registro => registro.UnidadeProprietariaId);
}

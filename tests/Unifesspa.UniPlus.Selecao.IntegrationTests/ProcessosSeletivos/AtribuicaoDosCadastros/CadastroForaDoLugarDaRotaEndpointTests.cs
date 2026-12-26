namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static ArquivosDoCadastroDeTeste;
using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class CadastroForaDoLugarDaRotaEndpointTests(CascadingFixture fixture)
{
    private const string CadastroNaoEncontrado = "uniplus.selecao.avaliacao.nao_encontrada";
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private static readonly string[] CamposDaRecusa = ["type", "title", "detail", "code"];

    [Theory(DisplayName = "Quem está só em outra banca não abre o cadastro nem o arquivo, e recebe a recusa do inexistente")]
    [InlineData(FuncaoNaBanca.Integrante)]
    [InlineData(FuncaoNaBanca.Presidencia)]
    public async Task Abrir_CadastroEArquivoDeOutraBanca_RespondeComoInexistente(FuncaoNaBanca funcao)
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarComPreAnaliseAsync(fixture, TipoDeBanca.AnaliseDocumental);
        CadastroComArquivos daAnalise = await cenario.NovoAsync(
            await cenario.Leitura.DesignarOutraAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        VinculosDaBanca outra = await DesignarNaHeteroidentificacaoAsync(cenario, funcao);

        await ConferirComoInexistentesAsync(cenario.Leitura, outra, daAnalise);

        await cenario.Leitura.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);
        await ConferirQueAbreNaBancaDeleAsync(cenario.Leitura, daAnalise);
    }

    [Fact(DisplayName = "O cadastro, o arquivo e o CPF de quem está nas duas bancas não abrem pela rota da outra etapa")]
    public async Task Abrir_CadastroArquivoECpfPelaRotaDeOutraEtapa_RespondeComoInexistente()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarComPreAnaliseAsync(fixture, TipoDeBanca.AnaliseDocumental);
        CadastroComArquivos cadastro = await cenario.NovoAsync(
            await cenario.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        await cenario.IdentificarAsync(cadastro);
        VinculosDaBanca outra = await DesignarNaHeteroidentificacaoAsync(cenario, FuncaoNaBanca.Presidencia);

        await ConferirQueAbreNaBancaDeleAsync(cenario.Leitura, cadastro);
        await ConferirComoInexistentesAsync(cenario.Leitura, outra, cadastro);
        await ConferirCpfSoNaBancaDeleAsync(cenario.Leitura, outra, cadastro);
    }

    [Fact(DisplayName = "A etapa que não é a da banca da rota recebe a recusa do processo inexistente, no cadastro e no arquivo")]
    public async Task Abrir_EtapaQueNaoEDaBanca_RespondeComoProcessoInexistente()
    {
        await using ArquivosDoCadastroDeTeste cenario = await CriarComPreAnaliseAsync(fixture, TipoDeBanca.AnaliseDocumental);
        CadastroComArquivos cadastro = await cenario.NovoAsync(
            await cenario.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        VinculosDaBanca outra = await DesignarNaHeteroidentificacaoAsync(cenario, FuncaoNaBanca.Presidencia);
        VinculosDaBanca dele = cenario.Leitura.Cenario.Banca;

        foreach (string caminho in Caminhos(cadastro.CadastroId, cadastro.Arquivos.Single().Id))
        {
            string[] trocada = await RecusaAsync(cenario.Leitura, Rota(cenario.Leitura, outra.EtapaId!.Value, dele, caminho), ProcessoNaoEncontrado);
            string[] inexistente = await RecusaAsync(cenario.Leitura, Rota(cenario.Leitura, Guid.NewGuid(), dele, caminho), ProcessoNaoEncontrado);
            trocada.Should().Equal(inexistente);
        }
    }

    private static async Task<VinculosDaBanca> DesignarNaHeteroidentificacaoAsync(ArquivosDoCadastroDeTeste cenario, FuncaoNaBanca funcao)
    {
        LeituraPelaRotaDeTeste leitura = cenario.Leitura;
        VinculosDaBanca banca = await leitura.Cenario.Designacoes.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao);
        await leitura.Pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo("Análise dos convocados"));
        await leitura.Cenario.Designacoes.DesignarAsync(banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, leitura.Pessoa.Conta), funcao);
        return banca;
    }

    private static async Task ConferirComoInexistentesAsync(LeituraPelaRotaDeTeste leitura, VinculosDaBanca banca, CadastroComArquivos cadastro)
    {
        string[] reais = Caminhos(cadastro.CadastroId, cadastro.Arquivos.Single().Id);
        string[] inexistentes = Caminhos(Guid.NewGuid(), Guid.NewGuid());
        foreach ((string real, string inexistente) in reais.Zip(inexistentes))
        {
            string[] recusa = await RecusaAsync(leitura, Rota(leitura, banca.EtapaId!.Value, banca, real), CadastroNaoEncontrado);
            recusa.Should().Equal(await RecusaAsync(leitura, Rota(leitura, banca.EtapaId!.Value, banca, inexistente), CadastroNaoEncontrado));
        }
    }

    private static async Task ConferirQueAbreNaBancaDeleAsync(LeituraPelaRotaDeTeste leitura, CadastroComArquivos cadastro)
    {
        foreach (string caminho in Caminhos(cadastro.CadastroId, cadastro.Arquivos.Single().Id))
        {
            using HttpResponseMessage resposta = await leitura.ObterAsync(caminho);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        }
    }

    private static async Task ConferirCpfSoNaBancaDeleAsync(LeituraPelaRotaDeTeste leitura, VinculosDaBanca outra, CadastroComArquivos cadastro)
    {
        string caminho = $"{Cadastro(cadastro.CadastroId)}/cpf/revelacao";
        using HttpResponseMessage naDele = await leitura.Pessoa.EnviarAsync(leitura.Rota(caminho), corpo: null, comChave: false);
        using HttpResponseMessage naOutra = await leitura.Pessoa.EnviarAsync(
            Rota(leitura, outra.EtapaId!.Value, outra, caminho), corpo: null, comChave: false);

        naDele.StatusCode.Should().Be(HttpStatusCode.OK, await naDele.Content.ReadAsStringAsync());
        naOutra.StatusCode.Should().Be(HttpStatusCode.NotFound, await naOutra.Content.ReadAsStringAsync());
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(naOutra)).GetProperty("code").GetString().Should().Be(CadastroNaoEncontrado);
    }

    private static string[] Caminhos(Guid cadastro, Guid arquivo) => [Cadastro(cadastro), Caminho(cadastro, arquivo)];

    private static string Rota(LeituraPelaRotaDeTeste leitura, Guid etapa, VinculosDaBanca banca, string caminho) =>
        RotaDe(leitura.Cenario.ProcessoId, banca.FaseId, etapa, banca.BancaId, caminho);

    private static async Task<string[]> RecusaAsync(LeituraPelaRotaDeTeste leitura, string rota, string codigo)
    {
        using HttpResponseMessage resposta = await leitura.EnviarAsync(rota);
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo.ToString());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
        return [.. CamposDaRecusa.Select(campo => corpo.GetProperty(campo).GetString()!)];
    }
}

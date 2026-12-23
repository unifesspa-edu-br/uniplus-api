namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDeChamada;

/// <summary>A lista, com os dados das pessoas, que a unidade confere antes de publicar a chamada.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConvocadosDaPropostaEndpointTests(CascadingFixture fixture)
{
    // Os testes dividem a unidade: a conta própria de cada um evita que herde a concessão que outro deixou.
    private readonly string _conta = $"conta-que-confere-a-lista-{Guid.CreateVersion7():N}";
    private const string Convocados = "ingresso:convocacoes:consultar";
    private const string Identificadores = "ingresso:dados-identificadores:consultar";
    private const string Sensiveis = "ingresso:dados-sensiveis:consultar";

    private static readonly string[] CamposDaConsulta =
    [
        "numeroInscricao", "notaFinal", "ordemDeClassificacao", "ordemDePreenchimento", "tipo",
        "modalidadeDaConvocacao", "modalidadeDaVaga", "modalidadesConcorridas",
    ];

    private static readonly string[] CamposIdentificadores = ["nome", "cpfMascarado"];

    [Fact(DisplayName = "Com todas as permissões, a lista vem pela ordem de classificação, com nome, CPF mascarado, nota e modalidades")]
    public async Task Get_TodasAsPermissoes_ListaCompleta()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComClassificacaoInvertidaAsync("lista completa");
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, Convocados, Identificadores, Sensiveis);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        JsonElement[] lista = await LerListaAsync(resposta);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        lista.Select(item => (Texto(item, "numeroInscricao"), Texto(item, "nome"), Texto(item, "notaFinal"))).Should().Equal(
            (SegundoNumero, PersonasDeTeste.NomeKevinCarvalho, "800.50"),
            (PrimeiroNumero, PersonasDeTeste.NomeSocialFernandaDrumond, "800.50"));
        lista.Select(item => item.GetProperty("ordemDePreenchimento").GetInt32()).Should().Equal(2, 1);
        ConferirCampos(lista, [.. CamposDaConsulta, .. CamposIdentificadores]);
        lista[0].GetProperty("modalidadesConcorridas").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("codigo").GetString().Should().Be(cenario.ModalidadeCodigo);
    }

    [Fact(DisplayName = "A resposta não traz CPF completo nem o nome civil de quem prefere o social, e o resumo é o dos totais")]
    public async Task Get_TodasAsPermissoes_SemCpfCompletoNemNomeCivil()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComClassificacaoInvertidaAsync("lista sem nome civil");
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, Convocados, Identificadores, Sensiveis);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        corpo.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond)
            .And.NotContain(PersonasDeTeste.FernandaDrumond.Valor)
            .And.NotContain(PersonasDeTeste.KevinCarvalho.Valor)
            .And.Contain("***.598.363-**");
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("resumoDaProposta").GetString()
            .Should().Be(await cenario.ResumoAsync());
    }

    [Theory(DisplayName = "Nome, CPF e pedido do FADA só vêm com a permissão de cada um, e o registro guarda a classe mais alta que a linha mostra")]
    [InlineData(false, false, Convocados)]
    [InlineData(true, false, Identificadores)]
    [InlineData(false, true, Sensiveis)]
    [InlineData(true, true, Sensiveis)]
    public async Task Get_ProcessoComFada_OmiteOQueFaltaERegistra(bool identificadores, bool sensiveis, string registrada)
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComFadaAsync("lista por permissão");
        string[] permissoes = [Convocados, identificadores ? Identificadores : Convocados, sensiveis ? Sensiveis : Convocados];
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, [.. permissoes.Distinct()]);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        ConferirCampos(await LerListaAsync(resposta), CamposEsperados(identificadores, sensiveis));
        cenario.Resultado!.LeiturasDoFada.Should().Be(sensiveis ? 1 : 0);
        ConferirUmRegistroPorInscricao(cenario, registrada);
    }

    [Fact(DisplayName = "No processo com FADA, cada pessoa mostra se pediu o acréscimo")]
    public async Task Get_ProcessoComFada_MostraQuemPediu()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComFadaAsync("lista com fada");
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, Convocados, Sensiveis);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        (await LerListaAsync(resposta))
            .Select(item => (Texto(item, "numeroInscricao"), item.GetProperty("solicitouFada").GetBoolean()))
            .Should().Equal((SegundoNumero, false), (PrimeiroNumero, true));
    }

    [Fact(DisplayName = "No processo sem FADA, o pedido não vem nem é lido, e a permissão dos dados sensíveis não é registrada")]
    public async Task Get_ProcessoSemFada_NaoRegistraASensivel()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComClassificacaoInvertidaAsync("lista sem fada");
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, Convocados, Identificadores, Sensiveis);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        ConferirCampos(await LerListaAsync(resposta), CamposEsperados(identificadores: true, sensiveis: false));
        cenario.Resultado!.LeiturasDoFada.Should().Be(0);
        ConferirUmRegistroPorInscricao(cenario, Identificadores);
    }

    [Fact(DisplayName = "O registro de acesso que não se grava devolve 503, sem dado de pessoa alguma")]
    public async Task Get_RegistroIndisponivel_503SemDado()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "lista sem registro");

        using HttpResponseMessage resposta = await cenario.ConsultarSemRegistroDasInscricoesAsync(Caminho(cenario.OfertaCursoId));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().NotContain(PrimeiroNumero).And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond);
    }

    [Fact(DisplayName = "O curso que não está no edital é 404, sem registro de inscrição")]
    public async Task Get_CursoForaDoEdital_404()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "curso fora do edital");
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, Convocados, Identificadores, Sensiveis);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(Caminho(Guid.CreateVersion7()), _conta);

        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.ingresso.chamada.curso_nao_encontrado");
        RegistrosDasInscricoes(cenario).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem consultar convocados é o mesmo 404 da fase inexistente, ainda que tenha as demais permissões")]
    public async Task Get_SemConsultarConvocados_404SemLeitura()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "lista sem alcance");
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, "ingresso:chamadas:consultar", Identificadores, Sensiveis);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
        cenario.Resultado!.Leituras.Should().Be(0);
    }

    [Fact(DisplayName = "Sem resultado publicado, a lista tem as mesmas recusas da consulta dos totais")]
    public async Task Get_SemResultado_422()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "lista sem resultado");
        await cenario.ConcederNaUnidadeDaFaseAsync(_conta, Convocados);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario);

        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal("uniplus.ingresso.chamada.classificacao_nao_publicada");
    }

    // Quem ocupou a segunda vaga tem a melhor classificação.
    private async Task<CenarioDaPublicacaoDeChamada> CriarComClassificacaoInvertidaAsync(string nome)
    {
        CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, nome);
        cenario.Resultado!.Mudar(classificado => classificado with
        {
            Desempenho = classificado.Desempenho with
            {
                NotaFinal = "800.50",
                OrdemDeClassificacao = 10 - classificado.OrdemDoPreenchimento,
            },
        });
        return cenario;
    }

    private async Task<CenarioDaPublicacaoDeChamada> CriarComFadaAsync(string nome)
    {
        CenarioDaPublicacaoDeChamada cenario = await CriarComClassificacaoInvertidaAsync(nome);
        cenario.Fada.Dado = "SOLICITA_FADA";
        cenario.Resultado!.PediramOFada = [cenario.PrimeiraInscricaoId];
        return cenario;
    }

    private static string Caminho(Guid ofertaCursoId) => $"/proposta/convocados?numero=1&ofertaCursoId={ofertaCursoId}";

    private Task<HttpResponseMessage> ConsultarAsync(CenarioDaPublicacaoDeChamada cenario) =>
        cenario.ConsultarAsync(Caminho(cenario.OfertaCursoId), _conta);

    private static async Task<JsonElement[]> LerListaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement[] lista = [.. (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("convocados").EnumerateArray()];
        lista.Should().HaveCount(2);
        return lista;
    }

    private static string? Texto(JsonElement item, string campo) => item.GetProperty(campo).GetString();

    private static void ConferirCampos(JsonElement[] lista, string[] esperados)
    {
        foreach (JsonElement item in lista)
        {
            item.EnumerateObject().Select(campo => campo.Name).Should().BeEquivalentTo(esperados);
        }
    }

    private static string[] CamposEsperados(bool identificadores, bool sensiveis) =>
    [
        .. CamposDaConsulta,
        .. CamposIdentificadores.Where(_ => identificadores),
        .. sensiveis ? ["solicitouFada"] : Array.Empty<string>(),
    ];

    private void ConferirUmRegistroPorInscricao(CenarioDaPublicacaoDeChamada cenario, string permissao)
    {
        IReadOnlyList<RegistroDecisaoAcesso> registros = RegistrosDasInscricoes(cenario);
        registros.Should().OnlyContain(registro => registro.Permitido && registro.Permissao == permissao);
        registros.Select(registro => registro.InscricaoId)
            .Should().BeEquivalentTo(new Guid?[] { cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId });
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be(codigo);
    }

    private IReadOnlyList<RegistroDecisaoAcesso> RegistrosDasInscricoes(CenarioDaPublicacaoDeChamada cenario) =>
        [.. cenario.Servicos.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == _conta && registro.InscricaoId is not null)];
}

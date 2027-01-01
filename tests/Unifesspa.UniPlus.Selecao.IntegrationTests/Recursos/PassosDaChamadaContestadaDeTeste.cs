namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>
/// O que os cenários do recurso contra uma chamada têm em comum: o recurso que a etapa declara, o parecer registrado pela API, o item
/// do edital publicado e a pessoa que integra a banca de recurso.
/// </summary>
internal static class PassosDaChamadaContestadaDeTeste
{
    private const string Ato = "RESULTADO_DA_PROVA";

    /// <summary>A etapa publica o preliminar, que abre o recurso, e o definitivo, que a publicação do edital exige de quem publica o preliminar.</summary>
    /// <param name="hashDaConferencia">O caractere do hash da regra de conferência; quem publica pela conferência do catálogo informa o dele.</param>
    internal static void DeclararORecursoDaEtapa(ProcessoSeletivo processo, TipoMotivoDeDecisao materia, char hashDaConferencia = 'd')
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        ProdutoDaEtapa preliminar = ProdutoDaEtapa.Criar(Ato, PapelDaPublicacaoPrevista.Preliminar);
        etapa.DefinirTiposDeDecisao([materia.Codigo()]).IsSuccess.Should().BeTrue();
        etapa.DefinirProdutos([preliminar, ProdutoDaEtapa.Criar(Ato, PapelDaPublicacaoPrevista.Definitivo)]).IsSuccess.Should().BeTrue();
        etapa.DefinirRecursos([RecursoComConferencia(processo, preliminar.Id, materia, hashDaConferencia)]).IsSuccess.Should().BeTrue();
    }

    /// <summary>Um motivo desfavorável da matéria, oferecido à etapa da banca.</summary>
    internal static async Task<MotivoDeDecisao> OferecerMotivoAsync(ArquivosDoCadastroDeTeste cadastros, TipoMotivoDeDecisao materia)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = cadastros.Leitura.Cenario.Designacoes;
        MotivoDeDecisao motivo = MotivoFicticioDeTeste.Novo(materia, SentidoDoMotivo.Desfavoravel);
        designacoes.Contexto.Add(motivo);
        await designacoes.Contexto.SaveChangesAsync();
        await designacoes.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {designacoes.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {cadastros.Leitura.Cenario.Banca.EtapaId!.Value}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}
            """);
        return motivo;
    }

    /// <summary>A pessoa que avalia o cadastro registra o parecer pela API.</summary>
    internal static async Task RegistrarParecerAsync(
        CascadingFixture fixture, ArquivosDoCadastroDeTeste cadastros, Guid cadastroId, object[] itens)
    {
        string cadastro = LeituraPelaRotaDeTeste.Cadastro(cadastroId);
        using HttpResponseMessage consulta = await cadastros.Leitura.ObterAsync(cadastro);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK, await consulta.Content.ReadAsStringAsync());
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Pedido(HttpMethod.Post, cadastros.Leitura.Rota($"{cadastro}/pareceres"), cadastros.Leitura.Pessoa.Conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Headers.TryAddWithoutValidation("If-Match", consulta.Headers.ETag!.Tag);
        pedido.Content = JsonContent.Create(new { itens, marcacoes = Array.Empty<JsonElement>() });
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    /// <summary>O item do edital que tem o recurso da única etapa.</summary>
    internal static async Task<(EtapaProcesso Etapa, IdentidadeDoItemDoEdital Item)> ItemComRecursoAsync(CenarioDeDesignacaoParaAutorizacao designacoes)
    {
        ConfiguracaoPublicada edital = await JulgamentoComRecursoNoBanco.EditalDaVersaoAsync(designacoes);
        EtapaProcesso etapa = edital.Avaliacao.Etapas.Single();
        return (etapa, IdentidadeDoItemDoEdital
            .Dos(edital.Cronograma.CronogramaFases, edital.Avaliacao.Etapas)[etapa.Recursos.Single().ProdutoAncoraId]);
    }

    /// <summary>Liga o parecer vigente do cadastro ao ato que publicou o resultado.</summary>
    internal static async Task LigarOParecerAoAtoAsync(CenarioDeDesignacaoParaAutorizacao designacoes, Guid cadastroId, Guid atoId)
    {
        Guid parecer = await designacoes.Contexto.PareceresDaBanca.AsNoTracking()
            .Where(item => item.AvaliacaoId == cadastroId).Select(static item => item.Id).SingleAsync();
        designacoes.Contexto.Add(ResultadoDaAvaliacao.DoParecerVigente(atoId, cadastroId, parecer));
        await designacoes.Contexto.SaveChangesAsync();
    }

    /// <returns>A conta da pessoa incluída na banca de recurso, com a permissão de julgar.</returns>
    internal static async Task<string> IncluirNaBancaDeRecursoAsync(
        CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao designacoes, VinculosDaBanca banca)
    {
        string conta = $"recurso.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId, CenarioDaVotacaoPelaApi.PermissaoDeJulgar);
        await designacoes.DesignarAsync(banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
        return conta;
    }

    internal static HttpRequestMessage Pedido(HttpMethod metodo, string rota, string conta)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return pedido;
    }

    /// <summary>A rota do julgamento na banca de recurso, à qual se acrescenta o que se quer dele.</summary>
    internal static string RotaDoJulgamento(Guid processoId, VinculosDaBanca banca, Guid julgamentoId) =>
        $"/api/selecao/processos-seletivos/{processoId}/fases/{banca.FaseId}/bancas/{banca.BancaId}/julgamentos-de-recurso/{julgamentoId}";

    private static RecursoDaEtapa RecursoComConferencia(
        ProcessoSeletivo processo, Guid preliminarId, TipoMotivoDeDecisao materia, char hashDaConferencia) =>
        RecursoDaEtapa.Criar(
            Regra(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo()),
            ParametrosDoRecursoDeTeste.DeclaradosDe(processo.CronogramaFases.Single().RegraRecurso!.Parametros),
            preliminarId,
            ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(
                materia, null, Regra(RegraDeProcedimentoDoRecurso.Conferencia.Codigo(), hashDaConferencia))])).Value!;

    private static ReferenciaRegra Regra(string codigo, char hash = 'd') => ReferenciaRegra.De(codigo, "v1", new string(hash, 64));
}

namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.ReexamePelaRotaDeTeste;

/// <summary>O reexame, pela API, do documento que a pessoa anexou de novo no recurso.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ReexameDoRecursoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Reexame_DepoisDoPrazo_ListaAbreConcluiERecusaASegundaPessoa()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);

        await ConferirAbreEConcluiAsync(parecer, cadastro, recurso);
        IReadOnlyList<ReexameDeDocumento> daPrimeira = await ConclusoesGravadasAsync(parecer);
        string segunda = await SegundaPessoaAsync(parecer);
        using HttpResponseMessage repetido = await ConcluirAsync(fixture, parecer, cadastro, recurso, segunda);

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(repetido, HttpStatusCode.Conflict, "uniplus.selecao.recurso.reexame_ja_concluido");
        await ConferirNaListaAsync(parecer, recurso, "CONCLUIDO");
        (await ConclusoesAsync(parecer)).Should().Be(1);
        (await ConclusoesGravadasAsync(parecer)).Should().BeEquivalentTo(daPrimeira);
    }

    // Os dois pedidos leem o documento por concluir; o segundo só responde depois de o primeiro gravar.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reexame_DisputadoPorDuasPessoas_SoUmaConcluiEAOutraRecebeJaConcluido(bool segundaComConteudoAceitavel)
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        string segunda = await SegundaPessoaAsync(parecer);
        object corpo = segundaComConteudoAceitavel ? Conclusao(parecer, cadastro) : new { itens = Array.Empty<object>() };

        using Disputa disputa = await DisputaPelaRotaDeTeste.DisputarAsync(fixture, parecer, cadastro,
            () => ConcluirAsync(fixture, parecer, cadastro, recurso, parecer.Leitura.Pessoa.Conta),
            () => EnviarConclusaoAsync(fixture, parecer, recurso, segunda, corpo));

        disputa.Primeira.StatusCode.Should().Be(HttpStatusCode.Created, await disputa.Primeira.Content.ReadAsStringAsync());
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(disputa.Segunda, HttpStatusCode.Conflict, "uniplus.selecao.recurso.reexame_ja_concluido");
        (await ConclusoesAsync(parecer)).Should().Be(1);
    }

    [Fact]
    public async Task Reexame_AntesDoFimDoPrazo_NaoApareceEmRotaNenhuma()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro, prazoEncerrado: false);

        JsonElement lista = await parecer.Leitura.CorpoAsync(Lista, "reexame-de-recurso-da-banca");
        using HttpResponseMessage aberto = await parecer.Leitura.ObterAsync($"{Lista}/{recurso.RecursoId}");
        using HttpResponseMessage arquivo = await parecer.Leitura.ObterAsync(Arquivo(recurso));
        using HttpResponseMessage concluido = await ConcluirAsync(fixture, parecer, cadastro, recurso, parecer.Leitura.Pessoa.Conta);

        lista.GetArrayLength().Should().Be(0);
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(aberto, HttpStatusCode.NotFound, "uniplus.selecao.recurso.reexame_nao_encontrado");
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(arquivo, HttpStatusCode.NotFound, "uniplus.selecao.recurso.reexame_nao_encontrado");
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(concluido, HttpStatusCode.NotFound, "uniplus.selecao.recurso.reexame_nao_encontrado");
    }

    // A lista do que se decide é a do servidor: o pedido que omite o documento por concluir é recusado.
    [Fact]
    public async Task Reexame_ConclusaoSemADecisaoDeUmDocumentoPorConcluir_Recusa()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, await ComParecerAsync(parecer));

        using HttpResponseMessage resposta = await EnviarConclusaoAsync(
            fixture, parecer, recurso, parecer.Leitura.Pessoa.Conta, new { itens = Array.Empty<object>() });

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(
            resposta, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_sem_decisao");
        (await ConclusoesAsync(parecer)).Should().Be(0);
    }

    [Fact]
    public async Task Reexame_DeInscricaoCancelada_RecusaAConclusao()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        await CancelarAsync(cadastro.InscricaoId);

        using HttpResponseMessage concluido = await ConcluirAsync(fixture, parecer, cadastro, recurso, parecer.Leitura.Pessoa.Conta);

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(concluido, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.inscricao.inscricao_cancelada");
        (await ConclusoesAsync(parecer)).Should().Be(0);
    }

    [Fact]
    public async Task Reexame_SemDesignacao_RecusaAsRotasSemRevelarORecurso()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        string conta = await SemDesignacaoAsync();
        RecursoComReenvio inexistente = recurso with { RecursoId = Guid.CreateVersion7() };

        List<HttpStatusCode> doExistente = await RotasComoAsync(parecer, cadastro, recurso, conta);
        List<HttpStatusCode> doInexistente = await RotasComoAsync(parecer, cadastro, inexistente, conta);

        doExistente.Should().HaveCount(4).And.OnlyContain(status => status == HttpStatusCode.Forbidden || status == HttpStatusCode.NotFound);
        doInexistente.Should().Equal(doExistente);
        (await ConclusoesAsync(parecer)).Should().Be(0);
    }

    private async Task<string> SemDesignacaoAsync()
    {
        string conta = $"sem.designacao.ficticia.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId,
            PermissaoSelecao.AvaliacoesAvaliar.Codigo);
        return conta;
    }

    private async Task<List<HttpStatusCode>> RotasComoAsync(
        ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, RecursoComReenvio recurso, string conta)
    {
        List<HttpStatusCode> status = [];
        foreach (string rota in new[] { Lista, $"{Lista}/{recurso.RecursoId}", Arquivo(recurso) })
        {
            using HttpResponseMessage resposta = await ObterAsync(fixture.Factory, parecer, rota, conta);
            status.Add(resposta.StatusCode);
        }

        using HttpResponseMessage concluido = await ConcluirAsync(fixture, parecer, cadastro, recurso, conta);
        status.Add(concluido.StatusCode);
        return status;
    }

    private async Task CancelarAsync(Guid inscricaoId)
    {
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        DateTimeOffset agora = DateTimeOffset.UtcNow;

        // Direto no registro: o cadastro de teste não tem o CPF cifrado que o cancelamento pela inscrição lê.
        (await banco.Inscricoes.Where(inscricao => inscricao.Id == inscricaoId).ExecuteUpdateAsync(colunas => colunas
            .SetProperty(static inscricao => inscricao.Situacao, SituacaoInscricao.Cancelada)
            .SetProperty(static inscricao => inscricao.CanceladaEm, agora)
            .SetProperty(static inscricao => inscricao.CanceladaPor, "conta-de-teste")
            .SetProperty(static inscricao => inscricao.MotivoDoCancelamento, "Desistência"))).Should().Be(1);
    }

    private async Task ConferirAbreEConcluiAsync(
        ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, RecursoComReenvio recurso)
    {
        await ConferirNaListaAsync(parecer, recurso, "PENDENTE");
        await ConferirAbertoAsync(parecer, cadastro, recurso);
        using HttpResponseMessage arquivo = await parecer.Leitura.ObterAsync(Arquivo(recurso));
        using HttpResponseMessage concluido = await ConcluirAsync(fixture, parecer, cadastro, recurso, parecer.Leitura.Pessoa.Conta);

        arquivo.StatusCode.Should().Be(HttpStatusCode.OK, await arquivo.Content.ReadAsStringAsync());
        concluido.StatusCode.Should().Be(HttpStatusCode.Created, await concluido.Content.ReadAsStringAsync());
    }

    private static async Task ConferirNaListaAsync(ParecerPelaRotaDeTeste parecer, RecursoComReenvio recurso, string situacao)
    {
        JsonElement lista = await parecer.Leitura.CorpoAsync(Lista, "reexame-de-recurso-da-banca");
        JsonElement unico = lista.EnumerateArray().Single();
        unico.GetProperty("recursoId").GetGuid().Should().Be(recurso.RecursoId);
        unico.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be(situacao);
        LeituraPelaRotaDeTeste.Campos(unico).Should().BeSubsetOf(
            ["recursoId", "numeroInscricao", "nome", "chamada", "situacao", "prazoEncerradoEm", "documentos", "concluidoEm", "_links"]);
    }

    private static async Task ConferirAbertoAsync(
        ParecerPelaRotaDeTeste parecer, CadastroParaParecer cadastro, RecursoComReenvio recurso)
    {
        JsonElement aberto = await parecer.Leitura.CorpoAsync($"{Lista}/{recurso.RecursoId}", "reexame-de-recurso-aberto");
        JsonElement item = aberto.GetProperty("itens").EnumerateArray().Single();
        item.GetProperty("itemId").GetGuid().Should().Be(cadastro.ItemId);
        item.GetProperty("arquivos").EnumerateArray().Single().GetProperty("arquivoId").GetGuid().Should().Be(recurso.ArquivoId);
        item.GetProperty("recusa").GetProperty("motivo").GetProperty("motivoDeDecisaoId").GetGuid()
            .Should().Be(parecer.MotivoDesfavoravel);
        aberto.GetProperty("podeConcluir").GetBoolean().Should().BeTrue();
    }

    private async Task<string> SegundaPessoaAsync(ParecerPelaRotaDeTeste parecer)
    {
        string conta = $"segunda.ficticia.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId,
            PermissaoSelecao.AvaliacoesAvaliar.Codigo);
        await parecer.Leitura.Cenario.DesignarAsync(new(TestAuthHandler.DefaultIssuer, conta));
        return conta;
    }

    private async Task<IReadOnlyList<ReexameDeDocumento>> ConclusoesGravadasAsync(ParecerPelaRotaDeTeste parecer)
    {
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        Guid banca = parecer.Leitura.Cenario.Banca.BancaId;
        return await banco.ReexamesDeDocumento.AsNoTracking().Where(conclusao => conclusao.BancaId == banca).ToListAsync();
    }

    private async Task<int> ConclusoesAsync(ParecerPelaRotaDeTeste parecer)
    {
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        Guid banca = parecer.Leitura.Cenario.Banca.BancaId;
        return await banco.ReexamesDeDocumento.CountAsync(conclusao => conclusao.BancaId == banca);
    }
}

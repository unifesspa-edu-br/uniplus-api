namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Diagnostics;
using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit.Abstractions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AssuncaoPelaRotaDeTeste;

/// <summary>
/// A relação das pessoas de uma análise e a indicação pela unidade no host real, numa análise com duas bancas em modo manual.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class IndicacaoDaBancaNoHostTests(CascadingFixture fixture, ITestOutputHelper saida)
{
    private readonly PedidosDaIndicacaoDeTeste _pedidos = new(fixture);

    [Fact]
    public async Task Indicar_ReenvioPedidoEnviadoSemFormularioEnviado_RecusaIndicacao()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_ReenvioPedidoEnviadoSemFormularioEnviado_RecusaIndicacao));
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1, SituacaoDoPreenchimento.Rascunho)).Single();
        await AcrescentarReenvioAsync(cenario, pessoa.ConvocacaoId);
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);
        using HttpResponseMessage resposta = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId]);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.indicacao_de_banca.envio_nao_concluido");
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    private static Task<int> AcrescentarReenvioAsync(Cenario cenario, Guid convocacaoId) => cenario.Convocados.NoBancoAsync(async db =>
    {
        PreenchimentoDoFormularioRecord formulario = await db.PreenchimentosDoFormulario.SingleAsync(p => p.ConvocacaoId == convocacaoId);
        db.PreenchimentosDoFormulario.Add(new PreenchimentoDoFormularioRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = formulario.InscricaoId,
            FormularioCodigo = formulario.FormularioCodigo,
            FaseChave = formulario.FaseChave,
            VersaoConfiguracaoId = formulario.VersaoConfiguracaoId,
            ConvocacaoId = formulario.ConvocacaoId,
            ModalidadeCodigo = formulario.ModalidadeCodigo,
            ModalidadeNome = formulario.ModalidadeNome,
            PedidoId = Guid.CreateVersion7(),
            Motivo = MotivoDoPreenchimento.ReenvioPedido,
            Situacao = SituacaoDoPreenchimento.Enviado,
            EnviadoEm = formulario.CreatedAt,
            CreatedAt = formulario.CreatedAt,
        });
        return await db.SaveChangesAsync();
    });

    [Fact(DisplayName = "A relação separa quem espera de quem não concluiu o envio, e passa a mostrar a banca indicada")]
    public async Task ListarEIndicar_DuasPessoas_GravaABancaEscolhida()
    {
        Cenario cenario = await PrepararAsync(nameof(ListarEIndicar_DuasPessoas_GravaABancaEscolhida));
        List<EnvioAConferir> convocados = await cenario.Convocados.ConvocarAsync(3);
        await cenario.VoltarAoRascunhoAsync(convocados[2].ConvocacaoId);
        Guid[] convocacoes = [.. convocados.Take(2).Select(static envio => envio.ConvocacaoId)];
        string rota = await cenario.RotaAsync(convocacoes[0]);

        await ConferirAntesDeIndicarAsync(cenario, rota, convocacoes, convocados[2].ConvocacaoId);
        using HttpResponseMessage resposta = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[1], convocacoes);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await CorpoAsync(resposta)).GetProperty("quantidade").GetInt32().Should().Be(2);
        await ConferirIndicadasAsync(cenario, convocacoes, cenario.Convocados.Bancas[1], _pedidos.Conta);
        await ConferirDepoisDeIndicarAsync(cenario, rota, convocacoes);
    }

    [Fact(DisplayName = "O total vem no cabeçalho só quando é pedido, e conta todas as páginas")]
    public async Task Listar_ComTotal_InformaTodasAsPaginas()
    {
        Cenario cenario = await PrepararAsync(nameof(Listar_ComTotal_InformaTodasAsPaginas));
        List<EnvioAConferir> convocados = await cenario.Convocados.ConvocarAsync(2);
        string rota = await cenario.RotaAsync(convocados[0].ConvocacaoId);

        using HttpResponseMessage semTotal = await ConsultarAsync(rota, Filtros(cenario), "?limit=1");
        using HttpResponseMessage comTotal = await ConsultarAsync(rota, Filtros(cenario), "?limit=1&include_total=true");

        semTotal.Headers.Contains("X-Total-Count").Should().BeFalse();
        comTotal.Headers.GetValues("X-Total-Count").Should().Equal("2");
        (await CorpoAsync(comTotal)).GetArrayLength().Should().Be(1);
    }

    [Fact(DisplayName = "Com uma pessoa sem envio concluído, a indicação é recusada na posição dela e ninguém é gravado")]
    public async Task Indicar_UmaSemEnvio_NaoGravaNinguem()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_UmaSemEnvio_NaoGravaNinguem));
        Guid[] convocacoes = [.. (await cenario.Convocados.ConvocarAsync(2)).Select(static envio => envio.ConvocacaoId)];
        await cenario.VoltarAoRascunhoAsync(convocacoes[1]);
        string rota = await cenario.RotaAsync(convocacoes[0]);

        using HttpResponseMessage resposta = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], convocacoes);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement corpo = await CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be("uniplus.selecao.indicacao_de_banca.envio_nao_concluido");
        corpo.GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("convocacaoIds[1]");
        (await cenario.Convocados.EncaminhamentosAsync(convocacoes)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A pessoa de outra chamada é recusada na posição dela e ninguém é gravado")]
    public async Task Indicar_PessoaDeOutraChamada_NaoGravaNinguem()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_PessoaDeOutraChamada_NaoGravaNinguem));
        Guid daChamada = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        Guid deOutra = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        string rota = await cenario.RotaAsync(daChamada);

        using HttpResponseMessage resposta = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [daChamada, deOutra]);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CorpoAsync(resposta)).GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("convocacaoIds[1]");
        (await cenario.Convocados.EncaminhamentosAsync(daChamada, deOutra)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca que a retificação inclui depois da chamada só pode ser indicada aos convocados das chamadas seguintes")]
    public async Task Indicar_BancaIncluidaDepoisDaChamada_ValeSoNasChamadasSeguintes()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_BancaIncluidaDepoisDaChamada_ValeSoNasChamadasSeguintes));
        Guid daAnterior = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        Guid incluida = await IncluirBancaProntaAsync(cenario);
        Guid daSeguinte = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        string rotaAnterior = await cenario.RotaAsync(daAnterior);

        using HttpResponseMessage recusada = await IndicarAsync(cenario, rotaAnterior, incluida, [daAnterior]);
        using HttpResponseMessage mantida = await IndicarAsync(cenario, rotaAnterior, cenario.Convocados.Bancas[1], [daAnterior]);
        using HttpResponseMessage aceita = await IndicarAsync(cenario, await cenario.RotaAsync(daSeguinte), incluida, [daSeguinte]);

        await ConferirBancaDeOutraAnaliseAsync(recusada);
        new[] { mantida.StatusCode, aceita.StatusCode }.Should().Equal(HttpStatusCode.Created, HttpStatusCode.Created);
        (await cenario.Convocados.EncaminhamentosAsync(daAnterior)).Single().BancaId.Should().Be(cenario.Convocados.Bancas[1]);
        (await cenario.Convocados.EncaminhamentosAsync(daSeguinte)).Single().BancaId.Should().Be(incluida);
    }

    [Fact(DisplayName = "Quem tem um dado faltando na inscrição aparece na relação nessa situação, e a indicação é recusada")]
    public async Task ListarEIndicar_DadoAusente_InformaASituacaoERecusa()
    {
        Cenario cenario = await PrepararAsync(nameof(ListarEIndicar_DadoAusente_InformaASituacaoERecusa), publicoPorResposta: true);
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);

        using HttpResponseMessage lista = await ConsultarAsync(rota, Filtros(cenario));
        using HttpResponseMessage recusada = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId]);

        (await CorpoAsync(lista))[0].GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("DADO_AUSENTE_NA_INSCRICAO");
        recusada.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CorpoAsync(recusada)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.indicacao_de_banca.dado_ausente_na_inscricao");
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A mesma chave de idempotência devolve a resposta gravada sem indicar outra vez")]
    public async Task Indicar_MesmaChave_DevolveAMesmaResposta()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_MesmaChave_DevolveAMesmaResposta));
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId], chave);
        using HttpResponseMessage repetida = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId], chave);

        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        repetida.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Duas indicações ao mesmo tempo da mesma pessoa, a bancas diferentes, deixam uma só banca")]
    public async Task Indicar_MesmaPessoaAoMesmoTempo_FicaComUmaBanca()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_MesmaPessoaAoMesmoTempo_FicaComUmaBanca));
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);

        HttpResponseMessage[] respostas = await Task.WhenAll(
            cenario.Convocados.Bancas.Select(banca => IndicarAsync(cenario, rota, banca, [pessoa.ConvocacaoId])));

        respostas.Select(static resposta => resposta.StatusCode).Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (await CorpoAsync(respostas.Single(static r => r.StatusCode == HttpStatusCode.Conflict))).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.indicacao_de_banca.ja_tem_banca");
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().ContainSingle();
        foreach (HttpResponseMessage resposta in respostas) resposta.Dispose();
    }

    [Fact(DisplayName = "Duas pessoas indicando ao mesmo tempo as mesmas cem convocações deixam todas com a banca de uma só delas")]
    public async Task Indicar_CemAoMesmoTempoPorDuasPessoas_FicamComAsEscolhasDeUmaSo()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_CemAoMesmoTempoPorDuasPessoas_FicamComAsEscolhasDeUmaSo));
        string outraConta = $"unidade.ficticia.{Guid.NewGuid():N}";
        await ConcederAIndicacaoAsync(outraConta);
        Guid[] convocacoes = [.. (await cenario.Convocados.ConvocarAsync(100)).Select(static envio => envio.ConvocacaoId)];
        string rota = await cenario.RotaAsync(convocacoes[0]);

        HttpResponseMessage[] respostas = await Task.WhenAll(
            IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], convocacoes),
            IndicarAsync(cenario, rota, cenario.Convocados.Bancas[1], [.. convocacoes.OrderDescending()], conta: outraConta));

        respostas.Select(static resposta => resposta.StatusCode).Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (int banca, string conta) = respostas[0].StatusCode == HttpStatusCode.Created ? (0, _pedidos.Conta) : (1, outraConta);
        await ConferirIndicadasAsync(cenario, convocacoes, cenario.Convocados.Bancas[banca], conta);
        foreach (HttpResponseMessage resposta in respostas) resposta.Dispose();
    }

    [Fact(DisplayName = "Numa chamada com duas mil pessoas, a lista, o total e a indicação de cem de uma vez contam todas")]
    public async Task ListarEIndicar_DuasMilPessoas_ContaTodas()
    {
        Cenario cenario = await PrepararAsync(nameof(ListarEIndicar_DuasMilPessoas_ContaTodas));
        List<EnvioAConferir> convocados = await cenario.Convocados.ConvocarAsync(2000);
        string rota = await cenario.RotaAsync(convocados[0].ConvocacaoId);
        object esperando = Filtros(cenario, situacao: "ESPERA_INDICACAO");

        using HttpResponseMessage aquecimento = await ConsultarAsync(rota, esperando, "?limit=100");
        using HttpResponseMessage pagina = await MedirAsync("Lista de cem", () => ConsultarAsync(rota, esperando, "?limit=100"));
        using HttpResponseMessage comTotal = await MedirAsync(
            "Lista de cem com o total", () => ConsultarAsync(rota, esperando, "?limit=100&include_total=true"));
        await IndicarAsCemDaPaginaAsync(cenario, rota, pagina);
        using HttpResponseMessage depois = await ConsultarAsync(rota, esperando, "?limit=100&include_total=true");

        comTotal.Headers.GetValues("X-Total-Count").Should().Equal("2000");
        depois.Headers.GetValues("X-Total-Count").Should().Equal("1900");
    }

    [Fact(DisplayName = "Sem a permissão na unidade da fase, a consulta e a indicação respondem como processo inexistente")]
    public async Task ListarEIndicar_SemPermissao_RespondeNaoEncontrado()
    {
        Cenario cenario = await PrepararAsync(nameof(ListarEIndicar_SemPermissao_RespondeNaoEncontrado), comPermissao: false);
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);

        using HttpResponseMessage lista = await ConsultarAsync(rota, Filtros(cenario));
        using HttpResponseMessage indicacao = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId]);

        lista.StatusCode.Should().Be(HttpStatusCode.NotFound);
        indicacao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    private static async Task ConferirIndicadasAsync(Cenario cenario, Guid[] convocacoes, Guid banca, string conta)
    {
        List<EncaminhamentoDaConvocacao> gravados = await cenario.Convocados.EncaminhamentosAsync(convocacoes);
        gravados.Select(static gravado => gravado.ConvocacaoId).Should().BeEquivalentTo(convocacoes);
        gravados.Should().OnlyContain(gravado => gravado.BancaId == banca && gravado.EncaminhadaPor == conta);
    }

    private static async Task<Guid> IncluirBancaProntaAsync(Cenario cenario)
    {
        Guid incluida = await cenario.Convocados.RetificarComMaisUmaBancaAsync();
        await cenario.Convocados.DesignarAsync(incluida);
        return incluida;
    }

    private static async Task ConferirBancaDeOutraAnaliseAsync(HttpResponseMessage recusada)
    {
        recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement erro = (await CorpoAsync(recusada)).GetProperty("errors")[0];
        erro.GetProperty("field").GetString().Should().Be("bancaId");
        erro.GetProperty("code").GetString().Should().Be("uniplus.selecao.indicacao_de_banca.banca_de_outra_analise");
    }

    /// <summary>A análise das duas bancas do processo é identificada pela primeira delas.</summary>
    private async Task<Cenario> PrepararAsync(string nome, bool comPermissao = true, bool publicoPorResposta = false)
    {
        ConvocadosParaAsBancasDeTeste convocados = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nome, publicoPorResposta: publicoPorResposta);
        foreach (Guid banca in convocados.Bancas) await convocados.DesignarAsync(banca);
        if (comPermissao) await ConcederAIndicacaoAsync(_pedidos.Conta);
        return new(convocados);
    }

    private Task<Guid> ConcederAIndicacaoAsync(string conta) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, conta, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.BancasIndicar.Codigo);

    private static string RotaDaFase(string rotaDaChamada) => ConvocadosParaAsBancasDeTeste.RotaDaFase(rotaDaChamada);

    private async Task<HttpResponseMessage> MedirAsync(string oQue, Func<Task<HttpResponseMessage>> pedido)
    {
        Stopwatch tempo = Stopwatch.StartNew();
        HttpResponseMessage resposta = await pedido();
        saida.WriteLine("{0}: {1} ms.", oQue, tempo.ElapsedMilliseconds);
        return resposta;
    }

    private async Task IndicarAsCemDaPaginaAsync(Cenario cenario, string rota, HttpResponseMessage pagina)
    {
        Guid[] cem = PedidosDaIndicacaoDeTeste.Convocacoes(await CorpoAsync(pagina));
        using HttpResponseMessage indicacao = await MedirAsync(
            "Indicação de cem", () => IndicarAsync(cenario, rota, cenario.Convocados.Bancas[1], cem));

        cem.Should().HaveCount(100).And.OnlyHaveUniqueItems();
        indicacao.StatusCode.Should().Be(HttpStatusCode.Created);
        (await cenario.Convocados.EncaminhamentosAsync(cem)).Should().HaveCount(100);
    }

    private async Task ConferirAntesDeIndicarAsync(Cenario cenario, string rota, Guid[] esperando, Guid semEnvio)
    {
        (await ConvocacoesNaSituacaoAsync(cenario, rota, "ESPERA_INDICACAO")).Should().BeEquivalentTo(esperando);
        (await ConvocacoesNaSituacaoAsync(cenario, rota, "ENVIO_NAO_CONCLUIDO")).Should().Equal(semEnvio);
    }

    // A relação e o resumo concordam sobre quem passou a ter banca.
    private async Task ConferirDepoisDeIndicarAsync(Cenario cenario, string rota, Guid[] indicadas)
    {
        (await ConvocacoesNaSituacaoAsync(cenario, rota, "ESPERA_INDICACAO")).Should().BeEmpty();
        (await ConvocacoesNaSituacaoAsync(cenario, rota, "COM_BANCA")).Should().BeEquivalentTo(indicadas);
        (await QuantidadesDoResumoAsync(cenario, rota)).Should().Contain([("COM_BANCA", indicadas.Length), ("ESPERA_INDICACAO", 0)]);
    }

    private static object Filtros(Cenario cenario, string? situacao = null) => new { analiseId = cenario.Convocados.Bancas[0], situacao };

    private Task<HttpResponseMessage> ConsultarAsync(string rota, object filtros, string parametros = "") =>
        _pedidos.EnviarAsync(HttpMethod.Post, $"{RotaDaFase(rota)}/convocacoes-da-analise/consulta{parametros}", filtros);

    private async Task<Guid[]> ConvocacoesNaSituacaoAsync(Cenario cenario, string rota, string situacao)
    {
        using HttpResponseMessage resposta = await ConsultarAsync(rota, Filtros(cenario, situacao));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        JsonElement lista = await CorpoAsync(resposta);
        lista.EnumerateArray().Select(static item => item.GetProperty("numeroInscricao").GetString())
            .Should().AllSatisfy(static numero => numero.Should().StartWith("UNI-"));
        return PedidosDaIndicacaoDeTeste.Convocacoes(lista);
    }

    private async Task<(string?, int)[]> QuantidadesDoResumoAsync(Cenario cenario, string rota)
    {
        using HttpResponseMessage resposta = await _pedidos.EnviarAsync(
            HttpMethod.Get, $"{RotaDaFase(rota)}/convocacoes-da-analise/resumo?analiseId={cenario.Convocados.Bancas[0]}");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        return [.. (await CorpoAsync(resposta)).GetProperty("situacoes").EnumerateArray().Select(static item =>
            (item.GetProperty("situacao").GetProperty("codigo").GetString(), item.GetProperty("quantidade").GetInt32()))];
    }

    private Task<HttpResponseMessage> IndicarAsync(Cenario cenario, string rota, Guid banca, Guid[] convocacoes, string? chave = null, string? conta = null) =>
        _pedidos.EnviarAsync(HttpMethod.Post, $"{rota}/indicacoes-de-banca",
            new { analiseId = cenario.Convocados.Bancas[0], bancaId = banca, convocacaoIds = convocacoes }, chave ?? Guid.NewGuid().ToString(), conta);

    private sealed record Cenario(ConvocadosParaAsBancasDeTeste Convocados)
    {
        internal Task<int> VoltarAoRascunhoAsync(Guid convocacaoId) => Convocados.NoBancoAsync(db => db.PreenchimentosDoFormulario
            .Where(p => p.ConvocacaoId == convocacaoId)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.Situacao, SituacaoDoPreenchimento.Rascunho).SetProperty(x => x.EnviadoEm, (DateTimeOffset?)null)));

        internal Task<string> RotaAsync(Guid convocacaoId) => Convocados.RotaDaChamadaAsync(convocacaoId);
    }
}

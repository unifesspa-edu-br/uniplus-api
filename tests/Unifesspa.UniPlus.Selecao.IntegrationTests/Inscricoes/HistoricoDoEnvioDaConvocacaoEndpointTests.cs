namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>O que o envio e o reenvio do formulário de uma convocação guardam no histórico (ADR-0141). Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class HistoricoDoEnvioDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Certidao = "CERTIDAO_DO_MENOR";

    private static readonly DateTimeOffset PrimeiroEnvio = new(2026, 2, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SegundoEnvio = PrimeiroEnvio.AddDays(1);

    private static readonly (string Documento, string? Pessoa)[] DocumentosDaFamilia =
        [("RG", null), ("CPF", null), ("RG_DO_MEMBRO", "mae"), ("CPF_DO_MEMBRO", "mae"), (Certidao, "filho")];

    [Fact(DisplayName = "O rascunho não entra no histórico, o primeiro envio registra tudo o que ficou enviado e o reenvio igual não registra nada")]
    public async Task Enviar_PrimeiroEnvioEReenvioIgual_RegistraUmaVez()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_PrimeiroEnvioEReenvioIgual_RegistraUmaVez));
        Guid convocacao = await PrepararAsync(candidata);
        (await HistoricoDasRespostasAsync(candidata)).Should().BeEmpty();
        (await HistoricoDosDocumentosAsync(candidata)).Should().BeEmpty();

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        candidata.IrPara(SegundoEnvio);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        await ConferirRespostasDoPrimeiroEnvioAsync(candidata);
        await ConferirDocumentosDoPrimeiroEnvioAsync(candidata);
    }

    private static async Task ConferirRespostasDoPrimeiroEnvioAsync(CandidataInscritaDeTeste candidata)
    {
        List<HistoricoDaResposta> registros = await HistoricoDasRespostasAsync(candidata);
        registros.Select(static h => (h.MembroId, h.DadoCodigo)).Should().BeEquivalentTo(await GravadasAsync(candidata))
            .And.Contain(("filho", IdadeDoMembro.Maioridade));
        registros.Should().OnlyContain(static h => h.Operacao == OperacaoDoHistoricoDaResposta.Gravado && h.RegistradoEm == PrimeiroEnvio
            && h.Autoria == AutoriaDoHistorico.PessoaCandidata && h.OcorrenciaId != null);
        registros.Select(static h => h.Conta).Distinct().Should().ContainSingle().Which.Should().Be(await ContaAsync(candidata));
    }

    private static async Task ConferirDocumentosDoPrimeiroEnvioAsync(CandidataInscritaDeTeste candidata)
    {
        List<HistoricoDoDocumento> registros = await HistoricoDosDocumentosAsync(candidata);
        registros.Select(static h => (h.TipoDocumentoCodigo, h.MembroId)).Should().BeEquivalentTo(DocumentosDaFamilia);
        registros.Should().OnlyContain(static h => h.Operacao == OperacaoDoHistoricoDoDocumento.Enviado
            && h.RegistradoEm == PrimeiroEnvio && h.Autoria == AutoriaDoHistorico.PessoaCandidata);
        registros.Should().OnlyContain(static h => h.OcorrenciaId != null == (h.MembroId != null), "o documento da pessoa da família aponta para ela");
    }

    [Fact(DisplayName = "A pessoa retirada no reenvio tem as respostas e o documento registrados como removidos, e a data mudada registra só o valor novo")]
    public async Task Enviar_FamiliaAlterada_RegistraSoOQueMudou()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_FamiliaAlterada_RegistraSoOQueMudou));
        Guid convocacao = await PrepararAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        string[] doFilho = [.. (await HistoricoDasRespostasAsync(candidata)).Where(static h => h.MembroId == "filho").Select(static h => h.DadoCodigo)];
        candidata.IrPara(SegundoEnvio);

        await EnviarComFamiliaAsync(candidata, convocacao, Candidata, MaeComOutraData);

        (await HistoricoDasRespostasAsync(candidata)).Where(static h => h.RegistradoEm == SegundoEnvio).Select(static h => (h.MembroId, h.DadoCodigo, NovoValor(h)))
            .Should().BeEquivalentTo(doFilho.Select(static dado => ((string?)"filho", dado, "removido"))
                .Append(("mae", IdadeDoMembro.Nascimento, "\"1976-06-13\"")));
        (await HistoricoDosDocumentosAsync(candidata)).Where(static h => h.RegistradoEm == SegundoEnvio)
            .Should().ContainSingle().Which.Should().Match<HistoricoDoDocumento>(static h => h.TipoDocumentoCodigo == Certidao
                && h.MembroId == "filho" && h.OcorrenciaId != null && h.Operacao == OperacaoDoHistoricoDoDocumento.Removido);
    }

    [Fact(DisplayName = "O arquivo trocado depois do envio só entra no histórico no reenvio: o antigo como substituído e o novo como enviado")]
    public async Task Enviar_ArquivoTrocado_RegistraSubstituicaoNoReenvio()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, nameof(Enviar_ArquivoTrocado_RegistraSubstituicaoNoReenvio));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid antigo = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        candidata.IrPara(SegundoEnvio);
        Guid novo = await TrocarAsync(candidata, convocacao, antigo);
        (await HistoricoDosDocumentosAsync(candidata)).Should().ContainSingle("a troca preparada ainda não vale");

        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

        (await HistoricoDosDocumentosAsync(candidata)).Select(static h => (h.ArquivoId, h.Operacao, h.RegistradoEm)).Should().BeEquivalentTo(
        [
            (antigo, OperacaoDoHistoricoDoDocumento.Enviado, PrimeiroEnvio),
            (antigo, OperacaoDoHistoricoDoDocumento.Substituido, SegundoEnvio),
            (novo, OperacaoDoHistoricoDoDocumento.Enviado, SegundoEnvio),
        ]);
    }

    private static string? NovoValor(HistoricoDaResposta registro) =>
        registro.Operacao == OperacaoDoHistoricoDaResposta.Removido ? "removido" : registro.ValorJson;

    private static readonly object MaeComOutraData = new
    {
        id = "mae",
        respostas = new Dictionary<string, string>
        {
            [ProcessoComFamiliaNaHabilitacaoDeTeste.Parentesco] = "PAI_OU_MAE",
            [IdadeDoMembro.Nascimento] = "1976-06-13",
        },
    };

    private static async Task<Guid> PrepararAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae, Filho);
        foreach ((string documento, string? pessoa) in DocumentosDaFamilia)
        {
            await AnexarVerificadoAsync(candidata, convocacao, documento, pessoa);
        }

        return convocacao;
    }

    private static async Task<Guid> TrocarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, Guid antigo)
    {
        using HttpResponseMessage removido = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, antigo);
        removido.IsSuccessStatusCode.Should().BeTrue(await removido.Content.ReadAsStringAsync());
        return (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
    }

    private static async Task EnviarComFamiliaAsync(CandidataInscritaDeTeste candidata, Guid convocacao, params object[] familia)
    {
        object corpo = new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = familia } };
        using HttpResponseMessage enviado = await candidata.EnviarFormularioAsync(
            convocacao, Habilitacao, corpo, await ETagAsync(candidata, convocacao));
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
    }

    private static Task<string> ContaAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Inscricoes.Where(i => i.Id == candidata.InscricaoId).Select(static i => i.ContaId).SingleAsync());

    private static Task<List<HistoricoDaResposta>> HistoricoDasRespostasAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Set<HistoricoDaResposta>().AsNoTracking()
            .Where(h => h.InscricaoId == candidata.InscricaoId && h.FaseChave == FaseDaChamada).ToListAsync());

    private static Task<List<HistoricoDoDocumento>> HistoricoDosDocumentosAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Set<HistoricoDoDocumento>().AsNoTracking()
            .Where(h => h.InscricaoId == candidata.InscricaoId && h.FaseChave == FaseDaChamada).ToListAsync());

    private static Task<List<(string?, string)>> GravadasAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(async db =>
    {
        var linhas = await (
            from resposta in db.RespostasDaInscricao
            join preenchimento in db.PreenchimentosDoFormulario on resposta.PreenchimentoId equals preenchimento.Id
            join pessoa in db.OcorrenciasDeGrupoDaInscricao on resposta.OcorrenciaId equals (Guid?)pessoa.Id
            where resposta.InscricaoId == candidata.InscricaoId && preenchimento.ConvocacaoId != null
            select new { pessoa.MembroId, resposta.DadoCodigo }).ToListAsync();
        return linhas.ConvertAll(static l => ((string?)l.MembroId, l.DadoCodigo));
    });

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso));
}

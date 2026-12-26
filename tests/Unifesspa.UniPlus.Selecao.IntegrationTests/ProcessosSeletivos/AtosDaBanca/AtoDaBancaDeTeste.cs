namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtosDaBanca;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

/// <summary>Os atos da banca que gravam.</summary>
public enum AtoQueGrava
{
    Parecer,
    Voto,
    ParecerFinal,
    Devolucao,
    Encerramento,
}

/// <summary>Um ato da banca pronto para ser enviado: quem o pratica, como enviá-lo e o que ele grava.</summary>
/// <param name="Cenario">O cenário a desfazer ao fim.</param>
/// <param name="Quem">A pessoa que pratica o ato.</param>
/// <param name="InscricaoId">A inscrição cujos dados o ato lê.</param>
/// <param name="Texto">O texto escrito pela banca que o ato envia.</param>
/// <param name="CodigoDaRepeticao">A recusa de praticar de novo o mesmo ato.</param>
/// <param name="ETagAsync">A versão vigente do cadastro.</param>
/// <param name="EnviarAsync">Envia o ato com a versão do cadastro e a chave de idempotência.</param>
/// <param name="GravadosAsync">Quantas vezes o ato ficou gravado.</param>
internal sealed record AtoDaBancaDeTeste(
    IAsyncDisposable Cenario,
    LeituraPelaRotaDeTeste Quem,
    Guid InscricaoId,
    string Texto,
    string CodigoDaRepeticao,
    Func<Task<string?>> ETagAsync,
    Func<string?, string, Task<HttpResponseMessage>> EnviarAsync,
    Func<Task<int>> GravadosAsync) : IAsyncDisposable
{
    private const string Explicacao = "O documento exigido não foi apresentado.";
    private const string Justificativa = "O documento precisa de outra conferência.";

    public ValueTask DisposeAsync() => Cenario.DisposeAsync();

    internal static Task<AtoDaBancaDeTeste> PrepararAsync(CascadingFixture fixture, AtoQueGrava ato) => ato switch
    {
        AtoQueGrava.Parecer => ParecerAsync(fixture),
        AtoQueGrava.Voto => VotoAsync(fixture),
        AtoQueGrava.ParecerFinal => ParecerFinalAsync(fixture),
        AtoQueGrava.Devolucao => DevolucaoAsync(fixture),
        AtoQueGrava.Encerramento => EncerramentoAsync(fixture),
        _ => throw new ArgumentOutOfRangeException(nameof(ato), ato, null),
    };

    private static async Task<AtoDaBancaDeTeste> ParecerAsync(CascadingFixture fixture)
    {
        ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        object corpo = cenario.CorpoIndeferido(cadastro, Explicacao);
        return new(cenario, cenario.Leitura, cadastro.InscricaoId, Explicacao, "uniplus.selecao.parecer_da_banca.repetido",
            async () => await cenario.ETagAsync(cadastro),
            (etag, chave) => cenario.RegistrarAsync(cadastro, corpo, etag, chave),
            () => cenario.PareceresAsync(cadastro));
    }

    private static async Task<AtoDaBancaDeTeste> DevolucaoAsync(CascadingFixture fixture)
    {
        ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        await cenario.ConcluirAsync(cadastro);
        return new(cenario, cenario.Leitura, cadastro.InscricaoId, Justificativa, "uniplus.selecao.avaliacao.nao_concluida",
            async () => await cenario.ETagAsync(cadastro),
            (etag, chave) => cenario.DevolverAsync(cadastro, Justificativa, etag, chave),
            async () => (await cenario.DevolucoesAsync(cadastro)).Count);
    }

    private static async Task<AtoDaBancaDeTeste> VotoAsync(CascadingFixture fixture)
    {
        VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        return DaVotacao(banca, cadastro, banca.Integrante, VotacaoPelaRotaDeTeste.Observacao,
            "uniplus.selecao.votacao.voto_repetido",
            (etag, chave) => banca.VotarAsync(banca.Integrante, cadastro, etag, chave: chave),
            () => banca.VotosAsync(cadastro));
    }

    private static async Task<AtoDaBancaDeTeste> ParecerFinalAsync(CascadingFixture fixture)
    {
        VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.DecidirAsync(cadastro);
        return DaVotacao(banca, cadastro, banca.Presidencia, VotacaoPelaRotaDeTeste.Fundamentacao,
            "uniplus.selecao.parecer_da_banca.repetido",
            (etag, chave) => banca.RegistrarParecerAsync(banca.Presidencia, cadastro, etag, chave: chave),
            () => banca.Presidencia.Cenario.Designacoes.Contexto.PareceresDaBanca.AsNoTracking()
                .CountAsync(parecer => parecer.AvaliacaoId == cadastro.AvaliacaoId));
    }

    private static async Task<AtoDaBancaDeTeste> EncerramentoAsync(CascadingFixture fixture)
    {
        VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro);
        await banca.VotarComSucessoAsync(banca.Presidencia, cadastro);
        return DaVotacao(banca, cadastro, banca.Presidencia, VotacaoPelaRotaDeTeste.Observacao,
            "uniplus.selecao.votacao.numero_encerrado",
            (_, chave) => banca.EncerrarAsync(banca.Presidencia, cadastro, chave: chave),
            () => banca.Presidencia.Cenario.Designacoes.Contexto.VotacoesDaAvaliacao.AsNoTracking()
                .CountAsync(votacao => votacao.AvaliacaoId == cadastro.AvaliacaoId));
    }

    private static AtoDaBancaDeTeste DaVotacao(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro,
        LeituraPelaRotaDeTeste quem, string texto, string codigoDaRepeticao,
        Func<string?, string, Task<HttpResponseMessage>> enviar, Func<Task<int>> gravados) =>
        new(banca, quem, cadastro.InscricaoId, texto, codigoDaRepeticao,
            async () => await VotacaoPelaRotaDeTeste.ETagAsync(quem, cadastro), enviar, gravados);
}

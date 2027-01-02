namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="DesignacaoId">A designação pela qual a pessoa recebe.</param>
/// <param name="Endereco">O e-mail institucional dela no processo.</param>
internal sealed record DestinatarioDaPreAnalise(Guid DesignacaoId, Email Endereco);

/// <summary>
/// Quem recebe o aviso da pré-análise sem conclusão, pela situação de exercício no instante: a presidência e a vice-presidência da
/// banca, ou quem as substitui, e quem está com os cadastros e segue em exercício.
/// </summary>
public sealed partial class QuemAvisarDaPreAnalise(
    IDesignacoesDeQuemAvaliaRepository designacoes, IContatoDaPessoaNoProcessoRepository contatos,
    ILogger<QuemAvisarDaPreAnalise> logger)
{
    internal async Task<IReadOnlyList<DestinatarioDaPreAnalise>> ListarAsync(
        BancaNaChamada banca, PreAnaliseSemConclusao semConclusao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        List<DestinatarioDaPreAnalise> destinatarios = [];
        foreach (DesignacaoNaBanca designacao in await PessoasAsync(
            banca.BancaId, semConclusao.DesignacoesComCadastro, instante, cancellationToken).ConfigureAwait(false))
        {
            if (await EnderecosAsync(banca, designacao.Pessoa, semConclusao.Quantidade, cancellationToken).ConfigureAwait(false)
                is [Email endereco, ..])
            {
                destinatarios.Add(new(designacao.Id, endereco));
            }
        }

        return destinatarios;
    }

    // A mesma pessoa com mais de um motivo recebe um aviso só, sempre pela mesma designação.
    private async Task<IReadOnlyList<DesignacaoNaBanca>> PessoasAsync(
        Guid bancaId, IReadOnlySet<Guid> comCadastro, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignacaoNaBanca> conducao =
            await designacoes.ListarNaConducaoDoTrabalhoAsync(bancaId, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DesignacaoNaBanca> emExercicio =
            await designacoes.ListarEmExercicioAsync([bancaId], instante, cancellationToken).ConfigureAwait(false);
        return [.. conducao.Concat(emExercicio.Where(designacao => comCadastro.Contains(designacao.Id)))
            .GroupBy(static designacao => (designacao.Pessoa.Emissor, designacao.Pessoa.ContaId))
            .Select(static daPessoa => daPessoa.OrderBy(static designacao => designacao.Id).First())];
    }

    // O endereço é lido e decifrado uma pessoa por vez: a falha de uma não impede as demais.
    private async Task<IReadOnlyList<Email>> EnderecosAsync(
        BancaNaChamada banca, PessoaDaBanca pessoa, int quantidade, CancellationToken cancellationToken)
    {
        try
        {
            return await LerEnderecosAsync(banca, pessoa, quantidade, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception erro)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LogFalhaNoEndereco(logger, banca.BancaId, quantidade, erro.GetType().Name);
            return [];
        }
    }

    private async Task<IReadOnlyList<Email>> LerEnderecosAsync(
        BancaNaChamada banca, PessoaDaBanca pessoa, int quantidade, CancellationToken cancellationToken)
    {
        IReadOnlyList<Email> enderecos = await contatos
            .ListarEmailsInstitucionaisAsync(banca.ProcessoSeletivoId, [pessoa], cancellationToken).ConfigureAwait(false);
        if (enderecos.Count == 0)
        {
            LogSemEndereco(logger, banca.BancaId, quantidade);
        }

        return enderecos;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Aviso de pré-análise não enviado a uma pessoa sem e-mail institucional. Banca {BancaId}; cadastros: {Quantidade}")]
    private static partial void LogSemEndereco(ILogger logger, Guid bancaId, int quantidade);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Falha ao ler o e-mail de uma pessoa da pré-análise. Banca {BancaId}; cadastros: {Quantidade}; tipo: {TipoDaFalha}")]
    private static partial void LogFalhaNoEndereco(ILogger logger, Guid bancaId, int quantidade, string tipoDaFalha);
}

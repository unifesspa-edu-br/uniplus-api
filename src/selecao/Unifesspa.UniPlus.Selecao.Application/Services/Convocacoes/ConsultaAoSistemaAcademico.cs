namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Kernel.Domain.ValueObjects;

/// <summary>
/// Pergunta ao sistema acadêmico quem tem vínculo ativo de graduação. É o único caminho da Seleção até ele, e não grava nada.
/// </summary>
/// <remarks>
/// A consulta espera outro sistema: quem chama não pode ter transação aberta, para não segurar conexão do banco nessa espera.
/// </remarks>
public sealed class ConsultaAoSistemaAcademico(IConsultaDoVinculoAtivo consulta, TimeProvider relogio)
{
    /// <summary>Quanto se espera por todos os grupos de uma consulta.</summary>
    public static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Consulta em grupos, um de cada vez, e para no primeiro sem resposta ou no fim do tempo. Quem não teve resposta não aparece,
    /// o que nunca quer dizer que não tem vínculo.
    /// </summary>
    public async Task<IReadOnlyDictionary<Cpf, bool>> ConsultarAsync(IEnumerable<Cpf> cpfs, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cpfs);

        using CancellationTokenSource prazo = new(TempoLimite, relogio);
        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        Dictionary<Cpf, bool> respostas = [];
        foreach (Cpf[] grupo in cpfs.Distinct().Chunk(IConsultaDoVinculoAtivo.MaximoDeCpfs))
        {
            if (await ConsultarGrupoAsync(grupo, limite.Token, cancellationToken).ConfigureAwait(false) is not VinculosObtidos obtidos) break;
            foreach (Cpf cpf in grupo) respostas[cpf] = obtidos.PossuiVinculoAtivo[cpf];
        }

        return respostas;
    }

    // O cancelamento pedido por quem chama segue adiante; o fim do tempo é só falta de resposta.
    private async Task<ResultadoDaConsultaDoVinculo?> ConsultarGrupoAsync(Cpf[] grupo, CancellationToken limite, CancellationToken deQuemChama)
    {
        try
        {
            return await consulta.ConsultarAsync(grupo, limite).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!deQuemChama.IsCancellationRequested)
        {
            return null;
        }
    }
}

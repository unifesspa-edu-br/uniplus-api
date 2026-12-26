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
    /// <summary>Quantidade máxima aceita pelo sistema acadêmico em cada consulta.</summary>
    public const int MaximoPorGrupo = IConsultaDoVinculoAtivo.MaximoDeCpfs;

    /// <summary>Quanto se espera por todos os grupos de uma consulta.</summary>
    public static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(15);

    /// <summary>Quantas vezes, no máximo, um grupo é consultado, contando a primeira.</summary>
    public const int MaximoDeConsultasComReducao = 4;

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

    /// <summary>
    /// Consulta um só grupo. Com resposta inesperada, repete com a primeira metade, até <see cref="MaximoDeConsultasComReducao"/>
    /// consultas no mesmo tempo limite: uma pessoa que faça falhar o grupo não impede a resposta das outras.
    /// </summary>
    public async Task<IReadOnlyDictionary<Cpf, bool>> ConsultarGrupoComReducaoAsync(
        IReadOnlyCollection<Cpf> cpfs, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cpfs);
        Cpf[] grupo = cpfs.Distinct().ToArray();
        if (grupo.Length == 0) return new Dictionary<Cpf, bool>();
        if (grupo.Length > IConsultaDoVinculoAtivo.MaximoDeCpfs)
            throw new ArgumentException("O grupo excede o limite da consulta.", nameof(cpfs));
        using CancellationTokenSource prazo = new(TempoLimite, relogio);
        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        return await ConsultarComReducaoAsync(grupo, limite.Token, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyDictionary<Cpf, bool>> ConsultarComReducaoAsync(
        Cpf[] grupo, CancellationToken limite, CancellationToken cancellationToken)
    {
        for (int consultas = 0; consultas < MaximoDeConsultasComReducao && !limite.IsCancellationRequested; consultas++)
        {
            ResultadoDaConsultaDoVinculo? resultado = await ConsultarGrupoAsync(grupo, limite, cancellationToken).ConfigureAwait(false);
            if (resultado is VinculosObtidos obtidos && !limite.IsCancellationRequested) return obtidos.PossuiVinculoAtivo;
            if (resultado is not VinculosNaoObtidos { Motivo: MotivoDaConsultaNaoObtida.RespostaInesperada } || grupo.Length == 1) break;
            grupo = grupo[..(grupo.Length / 2)];
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new Dictionary<Cpf, bool>();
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

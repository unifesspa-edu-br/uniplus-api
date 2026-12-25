namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;

/// <summary>
/// As versões do edital de um processo, cada uma lida do documento congelado uma só vez, e só se alguém a pedir, com as bancas que a
/// unidade cadastrou ao lado das que a versão declara.
/// </summary>
internal sealed class VersoesDoProcessoLidas(
    IReadOnlyList<VersaoConfiguracao> versoes, IRegistroCodecsEnvelope registroCodecs, BancasDaUnidade bancas)
{
    private readonly Dictionary<Guid, Result<EnvelopeReidratado>> _lidas = [];

    internal static async Task<VersoesDoProcessoLidas> DoProcessoAsync(IProcessoSeletivoRepository processos,
        IRegistroCodecsEnvelope registroCodecs, Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<VersaoConfiguracao> versoes = await processos.ObterVersoesAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return new(versoes, registroCodecs, await BancasDaUnidade.LerAsync(processos, processoSeletivoId, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>A versão que a chamada fixou; a falta dela é estado que a publicação da chamada não produz.</summary>
    public VersaoConfiguracao Fixada(Guid versaoConfiguracaoId) =>
        versoes.FirstOrDefault(v => v.Id == versaoConfiguracaoId)
            ?? throw new InvalidOperationException($"A versão {versaoConfiguracaoId}, fixada numa chamada, não existe entre as versões do processo.");

    /// <summary>
    /// A versão que vigorava no instante: a de maior vigência já iniciada, desempatada pelo número, como na leitura da versão vigente no
    /// banco. Nula quando nenhuma tinha começado a vigorar.
    /// </summary>
    public VersaoConfiguracao? VigenteEm(DateTimeOffset instante) =>
        versoes.Where(v => v.VigenteAPartirDe <= instante)
            .OrderByDescending(v => v.VigenteAPartirDe).ThenByDescending(v => v.NumeroVersao).FirstOrDefault();

    /// <summary>As versões publicadas depois da informada.</summary>
    public IEnumerable<VersaoConfiguracao> Posteriores(VersaoConfiguracao versao) =>
        versoes.Where(v => v.NumeroVersao > versao.NumeroVersao);

    /// <summary>O nome que a unidade deu à banca; nulo quando não deu nenhum.</summary>
    public string? NomeDaBancaDaUnidade(Guid bancaId) => bancas.NomeDa(bancaId);

    public Result<EnvelopeReidratado> Ler(VersaoConfiguracao versao)
    {
        if (!_lidas.TryGetValue(versao.Id, out Result<EnvelopeReidratado>? lida))
        {
            lida = ContextoDaVersaoFixadaResolver.Reidratar(versao, registroCodecs);
            if (lida.IsSuccess) bancas.AcrescentarA(lida.Value!.Configuracao);
            _lidas[versao.Id] = lida;
        }

        return lida;
    }
}

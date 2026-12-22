namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;

using Kernel.Results;

/// <summary>As versões do edital de um processo, cada uma lida do documento congelado uma só vez, e só se alguém a pedir.</summary>
internal sealed class VersoesDoProcessoLidas(IReadOnlyList<VersaoConfiguracao> versoes, IRegistroCodecsEnvelope registroCodecs)
{
    private readonly Dictionary<Guid, Result<EnvelopeReidratado>> _lidas = [];

    /// <summary>A versão que a chamada fixou; a falta dela é estado que a publicação da chamada não produz.</summary>
    public VersaoConfiguracao Fixada(Guid versaoConfiguracaoId) =>
        versoes.FirstOrDefault(v => v.Id == versaoConfiguracaoId)
            ?? throw new InvalidOperationException($"A versão {versaoConfiguracaoId}, fixada numa chamada, não existe entre as versões do processo.");

    /// <summary>As versões publicadas depois da informada.</summary>
    public IEnumerable<VersaoConfiguracao> Posteriores(VersaoConfiguracao versao) =>
        versoes.Where(v => v.NumeroVersao > versao.NumeroVersao);

    public Result<EnvelopeReidratado> Ler(VersaoConfiguracao versao)
    {
        if (!_lidas.TryGetValue(versao.Id, out Result<EnvelopeReidratado>? lida))
        {
            lida = ContextoDaVersaoFixadaResolver.Reidratar(versao, registroCodecs);
            _lidas[versao.Id] = lida;
        }

        return lida;
    }
}

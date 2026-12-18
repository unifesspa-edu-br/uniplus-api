namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

/// <summary>
/// As datas de referência dos dados calculados em cada versão divulgada do processo, até a que rege o ato, lidas das versões
/// congeladas e nunca do cadastro (ADR-0181).
/// </summary>
public sealed class DatasDeReferenciaDasVersoesDivulgadas(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs)
{
    internal async Task<DatasIntroduzidasPelasVersoes> LerAsync(Guid processoSeletivoId, int numeroDaVersaoQueRege, CancellationToken cancellationToken)
    {
        IReadOnlyList<VersaoConfiguracao> versoes = await processos.ObterVersoesAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return new([.. versoes.Where(v => v.NumeroVersao <= numeroDaVersaoQueRege).OrderBy(static v => v.NumeroVersao)], codecs);
    }
}

/// <summary>
/// A data de referência que vale para a inscrição já enviada que ainda não gravou o dado: a da primeira versão divulgada,
/// desde a fixada na inscrição, que traz a data do dado. A retificação seguinte que só muda a data não a troca, e a data
/// gravada na inscrição continua prevalecendo sobre todas (ADR-0181). Só se leem as versões desde a fixada, cada uma uma vez,
/// e a versão que não se lê recusa só as inscrições fixadas nela ou antes dela.
/// </summary>
internal sealed class DatasIntroduzidasPelasVersoes(VersaoConfiguracao[] versoes, IRegistroCodecsEnvelope codecs)
{
    private readonly Dictionary<Guid, Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>> _lidas = [];

    internal Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> ParaAInscricaoFixadaEm(Guid versaoFixadaId)
    {
        int primeira = Array.FindIndex(versoes, versao => versao.Id == versaoFixadaId);
        List<DatasDeReferenciaDosDados.DataDoDado> datas = [];
        foreach (VersaoConfiguracao versao in versoes.Skip(primeira < 0 ? versoes.Length : primeira))
        {
            Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> daVersao = Ler(versao);
            if (daVersao.IsFailure) return daVersao;
            datas.AddRange(daVersao.Value!);
        }
        return Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Success([.. datas.DistinctBy(static data => data.Dado, StringComparer.Ordinal)]);
    }

    private Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> Ler(VersaoConfiguracao versao)
    {
        if (_lidas.TryGetValue(versao.Id, out Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>? lida)) return lida;
        Result<EnvelopeReidratado> reidratada = ContextoDaVersaoFixadaResolver.Reidratar(versao, codecs);
        return _lidas[versao.Id] = reidratada.IsFailure ? Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Failure(reidratada.Error!)
            : Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Success(reidratada.Value!.Configuracao.DatasDeReferenciaDosDados);
    }
}

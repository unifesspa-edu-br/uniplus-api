namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Reconfere, ao congelar, as modalidades da convocação que as bancas das fases e das etapas atendem: uma só consulta ao cadastro
/// vivo para todos os códigos, a recusa de cada código que saiu do cadastro, no mesmo lote das demais (ADR-0125), e as cópias
/// vivas, com a origem atual, que o agregado recopia. O agregado não muda aqui.
/// </summary>
internal static class ReconferenciaDasModalidadesDasBancas
{
    private sealed record Declaracao(string Campo, string Citacao, IReadOnlyList<string> Codigos);

    public static async Task<Result<IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada>>> ConferirAsync(
        ProcessoSeletivo processo, IModalidadeReader modalidades, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(modalidades);

        Declaracao[] declaracoes = [.. DasFases(processo), .. DasEtapas(processo)];
        string[] codigos = [.. declaracoes.SelectMany(static declaracao => declaracao.Codigos).Distinct(StringComparer.Ordinal)];
        Dictionary<string, ModalidadeDaConvocacaoCopiada> vivas = codigos.Length == 0
            ? []
            : ModalidadesDaConvocacaoLidas.Copias(await modalidades.ListarVivosPorCodigosAsync(codigos, cancellationToken).ConfigureAwait(false));
        FieldError[] recusas = [.. declaracoes.SelectMany(declaracao => ModalidadesDaBanca.Resolver(declaracao.Codigos, vivas.GetValueOrDefault, declaracao.Campo, declaracao.Citacao).Errors)];

        return recusas.Length > 0
            ? Result<IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada>>.ValidationFailure(recusas)
            : Result<IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada>>.Success(vivas);
    }

    private static IEnumerable<Declaracao> DasFases(ProcessoSeletivo processo) =>
        processo.CronogramaFases.SelectMany((fase, indiceDaFase) => fase.BancasRequeridas
            .Select((banca, indiceDaBanca) => (Banca: banca, Campo: $"fases[{indiceDaFase}].bancasRequeridas[{indiceDaBanca}]"))
            .Where(static par => par.Banca.FiltroDeModalidadesDeclarado)
            .Select(par => new Declaracao(par.Campo, Citacao(par.Banca.Tipo, par.Banca.PosicaoNoTipo), Codigos(par.Banca.ModalidadesDaConvocacao))));

    private static IEnumerable<Declaracao> DasEtapas(ProcessoSeletivo processo) =>
        processo.Etapas.SelectMany((etapa, indiceDaEtapa) => etapa.Bancas
            .Select((banca, indiceDaBanca) => (Banca: banca, Campo: $"etapas[{indiceDaEtapa}].bancas[{indiceDaBanca}]"))
            .Where(static par => par.Banca.FiltroDeModalidadesDeclarado)
            .Select(par => new Declaracao(par.Campo, Citacao(par.Banca.Tipo, par.Banca.PosicaoNoTipo), Codigos(par.Banca.ModalidadesDaConvocacao))));

    private static string[] Codigos(IEnumerable<ModalidadeDaConvocacaoCopiada> modalidades) =>
        [.. modalidades.Select(static modalidade => modalidade.Codigo).Order(StringComparer.Ordinal)];

    private static string Citacao(TipoDeBancaCopiado tipo, int posicaoNoTipo) => $"{tipo.Codigo.Rotulo()} {posicaoNoTipo}";
}

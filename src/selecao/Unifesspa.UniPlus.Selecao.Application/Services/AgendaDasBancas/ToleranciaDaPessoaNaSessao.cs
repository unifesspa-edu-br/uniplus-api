namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê a tolerância de atraso da pessoa candidata que valia quando a sessão foi marcada: a da análise que a banca fazia na versão do edital
/// vigente naquele instante, identificada pela primeira banca que essa versão declara.
/// </summary>
public sealed class ToleranciaDaPessoaNaSessao(ConfiguracaoVigenteDoProcesso configuracoes, IParametrosDaEntrevistaRepository parametros)
{
    /// <returns>Os minutos; nulo quando a unidade não os tinha informado.</returns>
    /// <exception cref="InvalidOperationException">A versão vigente quando a sessão foi marcada não pôde ser lida.</exception>
    internal async Task<int?> LerAsync(Guid processoId, SessaoDaPessoaConvocada sessao, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> aoMarcar = await configuracoes.LerAsync(processoId, sessao.AgendadaEm, cancellationToken).ConfigureAwait(false);
        if (aoMarcar.IsFailure) throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(aoMarcar.Error!);
        if (PrimeiraBancaDaAnalise(aoMarcar.Value!.Configuracao, sessao.BancaId) is not { } primeiraBancaId) return null;
        DefinicaoDosParametrosDaEntrevista? definicao = await parametros
            .ObterVigenteEmAsync(processoId, primeiraBancaId, sessao.AgendadaEm, cancellationToken).ConfigureAwait(false);
        return definicao?.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos;
    }

    private static Guid? PrimeiraBancaDaAnalise(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        configuracao.Cronograma.CronogramaFases.SelectMany(fase => AnaliseComBancas.Da(fase, configuracao))
            .FirstOrDefault(analise => analise.TemABanca(bancaId))?.PrimeiraBancaId;
}

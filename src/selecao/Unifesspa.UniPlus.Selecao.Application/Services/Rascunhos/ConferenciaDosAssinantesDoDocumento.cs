namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Confere os assinantes das fases adotadas e os desconhecidos das fases não adotadas.</summary>
public sealed class ConferenciaDosAssinantesDoDocumento(LeituraDosAssinantesDaConfiguracao leitura)
{
    public async Task<Result<IReadOnlyList<FieldError>>> ConferirAsync(ConfiguracaoLida lida, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lida);
        IReadOnlyList<FaseCronograma> fases = lida.Configuracao.Cronograma.CronogramaFases;
        CadastroDosAssinantes cadastro = await leitura.LerAsync(null, fases, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> causasDasFases = ConferenciaDosAssinantesDasFases.Conferir(fases, cadastro);
        IReadOnlyList<FieldError> adotadas = PonteiroNoDocumento.Converter(ComChavesLocais(causasDasFases, fases), lida.Configuracao.Origem);
        IReadOnlyList<FieldError> naoAdotadas = await ConferirAsNaoAdotadasAsync(lida.FasesNaoAdotadasComAssinantes, cancellationToken).ConfigureAwait(false);
        FieldError[] causas = [.. adotadas, .. naoAdotadas];
        FieldError[] desconhecidos = [.. causas.Where(static causa => causa.Error.Code == AssinantesErrorCodes.NaoCadastrado)];
        return desconhecidos.Length > 0
            ? Result<IReadOnlyList<FieldError>>.ValidationFailure(desconhecidos)
            : Result<IReadOnlyList<FieldError>>.Success(causas);
    }

    private async Task<IReadOnlyList<FieldError>> ConferirAsNaoAdotadasAsync(IReadOnlyList<AssinantesDeFaseNaoAdotada> fases, CancellationToken cancellationToken)
    {
        if (fases.Count == 0) return [];
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas = await leitura.LerPessoasAsync(fases.SelectMany(static fase => fase.Codigos), cancellationToken).ConfigureAwait(false);
        CadastroDosAssinantes cadastro = CadastroDosAssinantes.Lido(pessoas, new EstruturaDasUnidadesAtivas([]), new HashSet<Guid>());
        return ConferenciaDosAssinantesDasFases.ConferirNaoAdotadas(fases, cadastro);
    }

    private static IReadOnlyList<FieldError> ComChavesLocais(IEnumerable<FieldError> causas, IReadOnlyList<FaseCronograma> fases) =>
        [.. causas.Select(causa => causa.Field is { } campo && campo.StartsWith("fases[", StringComparison.Ordinal) &&
            campo.IndexOf(']') is > 6 and var fim &&
            int.TryParse(campo.AsSpan(6, fim - 6), NumberStyles.None, CultureInfo.InvariantCulture, out int posicao) &&
            fases.ElementAtOrDefault(posicao) is { } fase
                ? causa with { Identificadores = [new IdentificadorDoItem("fases", fase.Chave.Valor)] }
                : causa)];
}

namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Confere os assinantes das fases adotadas pela leitura do documento.</summary>
public sealed class ConferenciaDosAssinantesDoDocumento(LeituraDosAssinantesDaConfiguracao leitura)
{
    public async Task<Result<IReadOnlyList<FieldError>>> ConferirAsync(ConfiguracaoLida lida, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lida);
        IReadOnlyList<FaseCronograma> fases = lida.Configuracao.Cronograma.CronogramaFases;
        CadastroDosAssinantes cadastro = await leitura.LerAsync(null, fases, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> causas = PonteiroNoDocumento.Converter(ConferenciaDosAssinantesDasFases.Conferir(fases, cadastro), lida.Configuracao.Origem);
        FieldError[] desconhecidos = [.. causas.Where(static causa => causa.Error.Code == AssinantesErrorCodes.NaoCadastrado)];
        return desconhecidos.Length > 0
            ? Result<IReadOnlyList<FieldError>>.ValidationFailure(desconhecidos)
            : Result<IReadOnlyList<FieldError>>.Success(causas);
    }
}

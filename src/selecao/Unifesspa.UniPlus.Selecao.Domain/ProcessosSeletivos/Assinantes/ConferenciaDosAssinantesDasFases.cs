namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

internal static class ConferenciaDosAssinantesDasFases
{
    internal static IReadOnlyList<FieldError> ConferirNaoAdotadas(IReadOnlyList<AssinantesDeFaseNaoAdotada> fases, CadastroDosAssinantes cadastro) =>
        [.. fases.SelectMany(fase => RegrasDosAssinantes.Conferir(fase.Codigos, null, cadastro.Pessoas, cadastro.Estrutura,
            $"fases[{fase.PosicaoNoDocumento}].assinantes", null).Errors
            .Where(static causa => causa.Error.Code == AssinantesErrorCodes.NaoCadastrado)
            .Select(causa => causa with { Field = PonteiroNoDocumento.Converter(causa.Field, OrigemNoDocumento.Identidade), Identificadores = [new IdentificadorDoItem("fases", fase.Chave)] }))];

    internal static IReadOnlyList<FieldError> Conferir(IReadOnlyList<FaseCronograma> fases, CadastroDosAssinantes cadastro)
    {
        List<FieldError> pessoas = [];
        List<FieldError> autoridade = [];
        for (int indice = 0; indice < fases.Count; indice++)
        {
            FaseCronograma fase = fases[indice];
            if (fase.Assinantes is null || (cadastro.FoiLido && !cadastro.FasesConferidas.Contains(fase.Id))) continue;
            Result resultado = RegrasDosAssinantes.Conferir(fase.Assinantes.Codigos, cadastro.FoiLido ? fase.UnidadeResponsavel?.OrigemId : null,
                cadastro.Pessoas, cadastro.Estrutura, $"fases[{indice}].assinantes", $"fases[{indice}]");
            pessoas.AddRange(resultado.Errors.Where(causa => EDaPessoa(causa) && (cadastro.FoiLido || causa.Error.Code == AssinantesErrorCodes.Repetido)));
            autoridade.AddRange(resultado.Errors.Where(static causa => !EDaPessoa(causa)));
        }

        return [.. pessoas, .. autoridade];
    }

    private static bool EDaPessoa(FieldError causa) => causa.Error.Code is not
        (AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase or AssinantesErrorCodes.HierarquiaComCiclo);
}

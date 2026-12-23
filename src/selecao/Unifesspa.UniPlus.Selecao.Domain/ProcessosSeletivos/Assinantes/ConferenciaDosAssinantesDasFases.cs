namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

internal static class ConferenciaDosAssinantesDasFases
{
    internal static IReadOnlyList<FieldError> ConferirNaoAdotadas(IReadOnlyList<AssinantesDeFaseNaoAdotada> fases, CadastroDosAssinantes cadastro) =>
        [.. fases.SelectMany(fase => Desconhecidos(fase.Codigos, cadastro.Pessoas, $"fases[{fase.PosicaoNoDocumento}].assinantes")
            .Select(causa => causa with { Field = PonteiroNoDocumento.Converter(causa.Field, OrigemNoDocumento.Identidade), Identificadores = [new IdentificadorDoItem("fases", fase.Chave)] }))];

    /// <summary>
    /// As pessoas da lista que o cadastro de assinantes não reconhece, por falta do primeiro aceite ou de cadastro, cada uma na posição dela em <paramref name="caminhoDaLista"/>.
    /// É a única causa que recusa a gravação: as demais aparecem no diagnóstico e impedem o congelamento.
    /// </summary>
    internal static IReadOnlyList<FieldError> Desconhecidos(
        IReadOnlyList<string> codigos, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas, string caminhoDaLista) =>
        [.. RegrasDosAssinantes.Conferir(codigos, null, pessoas, new EstruturaDasUnidadesAtivas([]), caminhoDaLista, null).Pessoas.Where(RecusaAGravacao)];

    internal static bool RecusaAGravacao(FieldError causa) => causa.Error.Code == AssinantesErrorCodes.NaoCadastrado;

    internal static IReadOnlyList<FieldError> Conferir(IReadOnlyList<FaseCronograma> fases, CadastroDosAssinantes cadastro)
    {
        List<FieldError> pessoas = [];
        List<FieldError> autoridade = [];
        for (int indice = 0; indice < fases.Count; indice++)
        {
            FaseCronograma fase = fases[indice];
            if (fase.Assinantes is null || (cadastro.FoiLido && !cadastro.FasesConferidas.Contains(fase.Id))) continue;
            (List<FieldError> Pessoas, List<FieldError> Autoridade) resultado = RegrasDosAssinantes.Conferir(fase.Assinantes.Codigos, cadastro.FoiLido ? fase.UnidadeResponsavel?.OrigemId : null,
                cadastro.Pessoas, cadastro.Estrutura, $"fases[{indice}].assinantes", $"fases[{indice}]");
            pessoas.AddRange(resultado.Pessoas.Where(causa => cadastro.FoiLido || causa.Error.Code == AssinantesErrorCodes.Repetido));
            autoridade.AddRange(resultado.Autoridade);
        }

        return [.. pessoas, .. autoridade];
    }

}

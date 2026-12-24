namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A unidade responsável da fase e a que cuida das bancas da etapa, resolvidas pelo código citado. A fase sem código fica sem
/// unidade, e a completude a recusa; na etapa a declaração é opcional. O código que o cadastro não tem deixa a fase ou a etapa sem
/// unidade e vira parte recusada, que a completude não repete.
/// </summary>
internal static class LeituraDaUnidadeResponsavel
{
    internal const string CampoDaEtapa = "unidadeDasBancas";

    internal static ValorLido<UnidadeResponsavelSnapshot?> Ler(FaseNoDocumento fase, CadastrosCitadosNoDocumento cadastros) =>
        Ler(fase.Referencias.UnidadeResponsavelCodigo, cadastros, () => NaoEncontrada(fase));

    internal static ValorLido<UnidadeResponsavelSnapshot?> Ler(EtapaNoDocumento etapa, CadastrosCitadosNoDocumento cadastros) =>
        Ler(etapa.UnidadeDasBancasCodigo, cadastros, () => NaoEncontrada(etapa));

    private static ValorLido<UnidadeResponsavelSnapshot?> Ler(string? codigo, CadastrosCitadosNoDocumento cadastros, Func<RecusaDaParte> naoEncontrada)
    {
        if (codigo is null)
        {
            return new(null, []);
        }

        UnidadeCitada? unidade = cadastros.Unidade(codigo);

        return unidade is null ? new(null, [naoEncontrada()]) : new(unidade.ComoResponsavel(), []);
    }

    private static RecusaDaParte NaoEncontrada(EtapaNoDocumento etapa) => new(
        CampoDaEtapa,
        CampoDaEtapa,
        etapa.PosicaoNoDocumento,
        etapa.Chave,
        new DomainError(
            EtapaProcessoErrorCodes.UnidadeDasBancasNaoEncontrada,
            "A unidade que cuida das bancas, citada pela etapa, não existe no cadastro de unidades ou foi removida."));

    private static RecusaDaParte NaoEncontrada(FaseNoDocumento fase) => new(
        FaseDeclarada.CampoDaUnidadeResponsavel,
        "unidadeResponsavel",
        fase.PosicaoNoDocumento,
        null,
        new DomainError(
            FaseCronogramaErrorCodes.UnidadeResponsavelNaoEncontrada,
            "A unidade responsável citada pela fase não existe no cadastro de unidades ou foi removida."));
}

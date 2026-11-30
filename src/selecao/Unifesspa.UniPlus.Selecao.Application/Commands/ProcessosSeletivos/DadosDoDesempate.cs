namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Os dados do candidato que um critério de desempate por predicado pode citar: o vocabulário fechado de dados
/// (ADR-0111), contra o qual a condição é conferida, e o catálogo de onde ele veio, para a conferência dos vínculos novos.
/// </summary>
/// <param name="Vocabulario">Os descritores dos dados de domínio conhecido no catálogo.</param>
/// <param name="Catalogo">Os dados do catálogo, por código.</param>
internal sealed record DadosDoDesempate(
    IReadOnlyDictionary<string, DescritorDadoCandidato> Vocabulario,
    IReadOnlyDictionary<string, DadoCandidatoView> Catalogo)
{
    public static async Task<DadosDoDesempate> LerAsync(IDadoCandidatoReader dadoCandidatoReader, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidatoView> dados = await dadoCandidatoReader
            .ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        return new(VocabularioDe(dados), dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal));
    }

    private static Dictionary<string, DescritorDadoCandidato> VocabularioDe(IReadOnlyList<DadoCandidatoView> dados) =>
        dados
            .Select(static dado => DescritorDe(dado))
            .OfType<DescritorDadoCandidato>()
            .ToDictionary(static descritor => descritor.Codigo, StringComparer.Ordinal);

    /// <summary>
    /// Um dado categórico de escopo-processo, com valores que só o processo conhece, não é representável no
    /// vocabulário fechado (ADR-0111): um predicado que o cite reprova como dado desconhecido.
    /// </summary>
    private static DescritorDadoCandidato? DescritorDe(DadoCandidatoView dado)
    {
        if (VocabularioDeDados.Classificar(dado) is not { } tipo || tipo == TipoDominioDado.CategoricoDinamico)
        {
            return null;
        }

        Result<DescritorDadoCandidato> descritor = DescritorDadoCandidato.Criar(dado.Codigo, tipo, dado.ValoresDominio);
        return descritor.IsSuccess ? descritor.Value : null;
    }
}

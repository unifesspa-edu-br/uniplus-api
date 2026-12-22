namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

/// <summary>
/// Se a inscrição enviada passa por cada lugar, com as respostas dela na versão do formulário que ela fixou, em cada modalidade
/// em que foi convocada. O dado calculado que a inscrição ainda não gravou vale só para esta avaliação.
/// </summary>
internal sealed class PublicoDosLugaresNaVersaoFixada(
    ContextoDaVersaoFixada contexto, IReadOnlyList<LugarQueRecebeConvocados> lugares, ILookup<Guid, string> modalidadesPorInscricao)
    : IAvaliacaoNaVersaoFixada<IReadOnlyDictionary<string, IReadOnlyList<Ternario>>>
{
    private readonly DadosDasCondicoesNaVersaoFixada _dados = new(contexto, lugares.Select(static lugar => lugar.CondicaoDoPublico).OfType<PredicadoDnf>());

    public bool CalculaDadoDeData => _dados.CalculaDadoDeData;

    public RespostasPedidas Pedidas => _dados.Pedidas;

    internal static Dictionary<string, DadoResolvido> SoAModalidade(string modalidade) =>
        new(StringComparer.Ordinal) { [ModalidadeDoCandidato.DadoDaConvocacao] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(modalidade)) };

    public IReadOnlyDictionary<string, IReadOnlyList<Ternario>> Avaliar(
        RespostasLidasParaOEnquadramento lida, EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas) =>
        modalidadesPorInscricao[lida.InscricaoId].Distinct(StringComparer.Ordinal).ToDictionary(
            static modalidade => modalidade,
            modalidade => PorLugar(_dados.Resolver(lida, envio, datas, SoAModalidade(modalidade)).Dados),
            StringComparer.Ordinal);

    private IReadOnlyList<Ternario> PorLugar(IReadOnlyDictionary<string, DadoResolvido> dados) => [.. lugares.Select(lugar => lugar.Recebe(dados))];
}

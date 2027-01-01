namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a unidade lê do modo de distribuição das pessoas entre as bancas.</summary>
internal static class ProjecaoDaFormaDeEncaminhamento
{
    internal const string AvisoSemDefinicao =
        "A unidade ainda não definiu o modo de distribuição das pessoas entre as bancas desta análise. Enquanto não definir, vale o modo "
        + "manual: a unidade indica a banca de cada pessoa.";

    /// <param name="naUnidade">A análise mostrada, com a unidade que cuida das bancas dela e o que o edital declara para ela.</param>
    /// <param name="emVigor">O modo que vale agora; nulo na análise que não o tem.</param>
    /// <param name="podeAlterar">Se quem consulta pode definir o modo e mudar o cadastro das bancas.</param>
    /// <param name="situacoes">A situação de cada banca da análise, por identificador.</param>
    /// <param name="cadastros">O que a unidade mantém das bancas.</param>
    /// <param name="daLista">Todas as análises mostradas, entre elas as da mesma fase ou etapa que esta.</param>
    internal static AnaliseComBancasDto NaLista(AnaliseNaUnidade naUnidade, FormaEmVigor? emVigor, bool podeAlterar,
        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes, CadastrosDasAnalises cadastros, IReadOnlyList<AnaliseComBancas> daLista) =>
        ProjecaoDaListaDeConferencia.Acrescentar(ProjecaoDasRegrasDoEdital.Acrescentar(
            DoCadastro(naUnidade.Analise, naUnidade.DadosDaUnidade, emVigor, podeAlterar, situacoes, cadastros, daLista), naUnidade),
            naUnidade.Analise, cadastros);

    private static AnaliseComBancasDto DoCadastro(AnaliseComBancas analise, UnidadeResponsavelSnapshot unidade, FormaEmVigor? emVigor, bool podeAlterar,
        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes, CadastrosDasAnalises cadastros, IReadOnlyList<AnaliseComBancas> daLista) => ProjecaoDoCadastroDasBancas.ComToleranciasEAntecedencia(new(
        podeAlterar, analise.PrimeiraBancaId, analise.EtapaId, analise.Tipo.Nome, CodigoComRotulo<TipoDeBanca>.De(analise.Tipo.Codigo), analise.Modalidades,
        ProjecaoDoCadastroDasBancas.Bancas(analise, situacoes, cadastros), emVigor is null ? null : DaAnalise(emVigor))
        {
            Unidade = new(unidade.Sigla, unidade.Nome),
            NomeDaFase = analise.NomeDaFase,
            NomeDaEtapa = analise.NomeDaEtapa,
            InicioDoPeriodo = analise.PeriodoDoCronograma.Inicio,
            FimDoPeriodo = analise.PeriodoDoCronograma.Fim,
            JulgaRecurso = analise.Tipo.JulgaRecurso,
            AceitaOutraBanca = analise.RecusasDeOutraBanca(cadastros.EstaEncerrada).Count == 0,
            FaltaSegundaBanca = analise.FaltaSegundaBanca(daLista, cadastros.EstaEncerrada),
            TemEntrevista = analise.RecusasDosParametrosDaEntrevista().Count == 0,
            DuracaoDaEntrevistaEmMinutos = ProjecaoDoCadastroDasBancas.Parametros(analise, cadastros)?.DuracaoEmMinutos,
            EtagDosParametrosDaEntrevista = ProjecaoDoCadastroDasBancas.RevisaoDosParametros(analise, cadastros).ETag,
        }, analise, cadastros);

    private static FormaDeEncaminhamentoDaAnaliseDto DaAnalise(FormaEmVigor emVigor) =>
        new(CodigoComRotulo<FormaDeEncaminhamento>.De(emVigor.Forma), emVigor.Definida, emVigor.ETag, Aviso(emVigor));

    /// <param name="mudancas">As definições da análise, da mais recente à mais antiga: a primeira é a que vale.</param>
    internal static FormaDeEncaminhamentoLidaDto ComHistorico(IReadOnlyList<DefinicaoDaFormaDeEncaminhamento> mudancas)
    {
        FormaEmVigor emVigor = mudancas.Count == 0 ? FormaEmVigor.SemDefinicao : mudancas[0].ComoFormaEmVigor();
        return new(
            new(CodigoComRotulo<FormaDeEncaminhamento>.De(emVigor.Forma), emVigor.Definida, Aviso(emVigor), [.. mudancas.Select(Mudanca)]),
            emVigor.ETag);
    }

    private static string? Aviso(FormaEmVigor emVigor) => emVigor.Definida ? null : AvisoSemDefinicao;

    private static MudancaDaFormaDeEncaminhamentoDto Mudanca(DefinicaoDaFormaDeEncaminhamento definicao) => new(
        definicao.Numero,
        definicao.FormaAnterior is { } anterior ? CodigoComRotulo<FormaDeEncaminhamento>.De(anterior) : null,
        CodigoComRotulo<FormaDeEncaminhamento>.De(definicao.Forma),
        definicao.DefinidaEm,
        definicao.DefinidaPorNome);
}

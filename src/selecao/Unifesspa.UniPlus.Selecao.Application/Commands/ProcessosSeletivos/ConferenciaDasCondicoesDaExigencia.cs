namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;
using Domain.ProcessosSeletivos.Exigencias;
using Domain.ProcessosSeletivos.Formularios;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Resolve as condições de gatilho de uma regra de documento. Monta uma <see cref="CondicaoDnf"/> por linha, agrupa em
/// <see cref="PredicadoDnf"/> para validar dado no vocabulário fechado, operador contra domínio e valor
/// contra domínio — estático ou dinâmico, contra o atendimento especializado do processo — e só então converte para as
/// entidades <see cref="CondicaoGatilho"/> que o domínio persiste.
/// </summary>
internal static class ConferenciaDasCondicoesDaExigencia
{
    /// <summary>
    /// Resolve e confere as condições da regra de documento, inclusive a fase dos dados: a condição não pode citar dado
    /// cuja fase de resolução é posterior à fase em que o documento é exigido, porque o gatilho não teria
    /// como já estar resolvido para o candidato (UNI-REQ-0077, UNI-REQ-0144).
    /// </summary>
    public static Result<IReadOnlyList<CondicaoGatilho>> Resolver(
        ItemDocumentoExigidoInput documento, ProcessoSeletivo processo, DadosDoGatilho dados, string? grupoDaRepeticao,
        ListasVaziasJaGravadas? listasVaziasJaGravadas = null)
    {
        List<(int Posicao, int Clausula, CondicaoDnf Condicao)> linhas = [];
        List<(int Posicao, CondicaoGatilho Condicao)> gatilhos = [];
        List<FieldError> recusas = [];
        for (int posicao = 0; posicao < documento.Condicoes().Count; posicao++)
        {
            LerCondicao(documento.Condicoes()[posicao], posicao, linhas, gatilhos, recusas);
        }

        IReadOnlySet<string> universo = UniversoDaRegraDeDocumento(processo, dados, grupoDaRepeticao);
        recusas.AddRange(Conferidas(linhas, dados, universo, listasVaziasJaGravadas ?? ListasGravadas(processo)));
        recusas.AddRange(ConferirFaseDoGatilho(linhas, documento, processo, dados, universo));
        return recusas.Count > 0 ? Result<IReadOnlyList<CondicaoGatilho>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<CondicaoGatilho>>.Success([.. gatilhos.Select(static gatilho => gatilho.Condicao)]);
    }

    // A regra de documento repetida cita, além dos dados do candidato, os campos do grupo pelo
    // qual se repete, avaliados em cada ocorrência (ADR-0138). Fora dela, o campo de membro não está no
    // universo e é recusado.
    private static HashSet<string> UniversoDaRegraDeDocumento(ProcessoSeletivo processo, DadosDoGatilho dados, string? grupoDaRepeticao) =>
        new(dados.Resolviveis.Concat(RegrasDasExigencias.CamposDoGrupo(processo.Declaracao(), grupoDaRepeticao)), StringComparer.Ordinal);

    private static ListasVaziasJaGravadas ListasGravadas(ProcessoSeletivo processo) =>
        ListasVaziasJaGravadas.De(processo.Declaracao().Exigencias.DocumentosExigidos
            .SelectMany(static documento => documento.Condicoes)
            .Select(static condicao => CondicaoDnf.Criar(condicao.Dado, condicao.Operador, condicao.Valor).Value!));

    // O universo de dados que o processo resolve entra aqui, e não nulo: um gatilho que cita dado que o
    // certame não coleta, não deriva e não obtém do candidato nunca se resolve para ninguém, e a exigência
    // ficaria pendente para sempre — pior que recusar, porque parece funcionar.
    private static IReadOnlyList<FieldError> Conferidas(
        List<(int Posicao, int Clausula, CondicaoDnf Condicao)> linhas, DadosDoGatilho dados, IReadOnlySet<string> universo,
        ListasVaziasJaGravadas listasGravadas)
    {
        var ordenadas = linhas.OrderBy(static linha => linha.Clausula).ToList();
        Result<PredicadoDnf> predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([.. ordenadas.Select(static linha => (linha.Clausula, linha.Condicao))]);
        if (predicado.IsFailure) return predicado.Errors;
        var grupos = ordenadas.GroupBy(static linha => linha.Clausula).ToList();
        return [.. PredicadoDnfValidador.ConferirCondicoes(predicado.Value!, dados.Vocabulario, universo, dados.DominiosDinamicos, listasGravadas)
            .Select(recusa => (Recusa: recusa, Posicao: grupos[recusa.Clausula].ElementAt(recusa.Condicao).Posicao))
            .OrderBy(static item => item.Posicao)
            .Select(static item => item.Recusa.NaCondicao.NoCaminhoDoItem(CaminhoDaCondicao(item.Posicao)))];
    }

    private static string CaminhoDaCondicao(int posicao) => $"{AplicabilidadeDaExigenciaInput.CaminhoDasCondicoes}[{posicao}]";

    private static void LerCondicao(
        CondicaoGatilhoInput declarada, int posicao, List<(int Posicao, int Clausula, CondicaoDnf Condicao)> linhas,
        List<(int Posicao, CondicaoGatilho Condicao)> gatilhos, List<FieldError> recusas)
    {
        Result<CondicaoDnf> condicao = CondicaoDnf.CriarInformada(declarada.Dado, declarada.Operador, InterpretarValor(declarada.Valor));
        recusas.AddRange(condicao.Errors.Select(recusa => recusa.NoCaminhoDe(CaminhoDaCondicao(posicao))));
        if (condicao.IsSuccess && declarada.Clausula is int clausula)
        {
            linhas.Add((posicao, clausula, condicao.Value!));
            Result<CondicaoGatilho> gatilho = CondicaoGatilho.Criar(clausula, condicao.Value!.Dado, condicao.Value.Operador, condicao.Value.Valor);
            if (gatilho.IsFailure) recusas.Add(new FieldError($"{CaminhoDaCondicao(posicao)}.clausula", gatilho.Error!));
            else gatilhos.Add((posicao, gatilho.Value!));
        }
    }

    // A fase efetiva do dado, e o formulário que a exigência cita, são conferidos por
    // ProcessoSeletivo.RecusaDeFaseDoGatilho. A fase da própria exigência fora do cronograma, e o código do
    // formulário que a fase não responde, são decididos por DefinirDocumentosExigidos; o formulário que falta só é recusado na publicação.
    private static IReadOnlyList<FieldError> ConferirFaseDoGatilho(
        IReadOnlyList<(int Posicao, int Clausula, CondicaoDnf Condicao)> linhas, ItemDocumentoExigidoInput documento,
        ProcessoSeletivo processo, DadosDoGatilho dados, IReadOnlySet<string> universo)
    {
        if (documento.FaseId() is not { } fase) return [];
        ConfiguracaoDeclarada configuracao = processo.Declaracao();
        CodigoDoFormulario? formulario = EscritaDaExigencia.FormularioDoCodigo(documento.FormularioCodigo());
        return [.. linhas.Where(linha => dados.Vocabulario.ContainsKey(linha.Condicao.Dado) && universo.Contains(linha.Condicao.Dado))
            .Select(linha => (linha.Posicao, Recusa: FaseEfetivaDoDado.RecusaDeFaseDoGatilho(
                configuracao, linha.Condicao.Dado, fase, formulario, dados.PontoResolucaoPorDado, dados.MembroPorAgregado)))
            .Where(static item => item.Recusa is not null)
            .Select(static item => new FieldError($"{CaminhoDaCondicao(item.Posicao)}.dado", item.Recusa!))];
    }

    // Texto JSON válido (booleano, número, string entre aspas, array para ALGUM_DE) é interpretado como tal; o
    // que não é JSON válido é o escalar de string que representa. O valor ausente fica sem valor algum, e é a condição
    // que o recusa, no campo, junto das demais recusas dela.
    private static JsonElement InterpretarValor(string? valor)
    {
        if (valor is null)
        {
            return default;
        }

        try
        {
            using JsonDocument documento = JsonDocument.Parse(valor);
            return documento.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(valor);
        }
    }
}

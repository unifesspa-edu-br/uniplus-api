namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public static class CadastroDaBancaErrors
{
    public static DomainError NomeObrigatorio() => new(CadastroDaBancaErrorCodes.NomeObrigatorio, "Informe o nome da banca.");

    public static DomainError NomeAcimaDoLimite() => new(CadastroDaBancaErrorCodes.NomeAcimaDoLimite,
        $"O nome da banca aceita até {CadastroDaBanca.MaximoDeCaracteresDoNome} caracteres.");

    public static DomainError LocalAcimaDoLimite() => new(CadastroDaBancaErrorCodes.LocalAcimaDoLimite,
        $"O local de trabalho da banca aceita até {CadastroDaBanca.MaximoDeCaracteresDoLocal} caracteres.");

    public static DomainError PeriodoSemInicioOuTermino() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "Informe o início e o término do período de trabalho.");

    public static DomainError PeriodoComTerminoAntesDoInicio() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "O término do período de trabalho deve ser depois do início.");

    public static DomainError PeriodoComChamadaInvalida() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "O número da chamada do período de trabalho começa em 1.");

    public static DomainError PeriodoSemChamada() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "Informe o número da chamada do período de trabalho.");

    public static DomainError PeriodoComChamadaEmFaseSemChamadas() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "A fase não é organizada em chamadas. Retire o número da chamada do período de trabalho.");

    /// <summary>A recusa que mostra os limites que o cronograma impõe; ao menos um deles existe.</summary>
    internal static DomainError PeriodoDeTrabalhoForaDoCronograma(LimiteDosPeriodosDeTrabalho limite)
    {
        (string Exigencia, DateTimeOffset? Instante)[] extremos =
            [("começar a partir de", limite.Periodo.Inicio), ("terminar até", limite.Periodo.Fim)];
        string exigido = string.Join(" e ", extremos.Where(static extremo => extremo.Instante is not null)
            .Select(extremo => $"{extremo.Exigencia} {FormatacaoDeInstante.Formatar(extremo.Instante!.Value, limite.Fuso)}"));
        return new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoForaDoCronograma,
            $"Pelo cronograma, o período de trabalho deve {exigido}, no horário de {FusoInstitucional.Nome}.");
    }

    public static DomainError PeriodosDeTrabalhoSobrepostos() => new(CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos,
        "O período de trabalho coincide em parte com outro da mesma banca.");

    public static DomainError IntegranteComHorarioCoincidente() => new(CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente,
        "Há pessoa que atua nesta banca e em outra da mesma análise. As duas precisam ter períodos de trabalho, e eles não podem coincidir "
        + "enquanto ela atuar em ambas.");

    public static DomainError DuracaoDaEntrevistaInvalida() => new(CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida,
        "Informe a duração da entrevista em minutos, a partir de 1.");

    public static DomainError ToleranciaDeAtrasoDaPessoaCandidataInvalida() => new(CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida,
        "Informe a tolerância de atraso da pessoa candidata em minutos, a partir de zero, ou deixe em branco.");

    public static DomainError ToleranciaDeAtrasoDaBancaInvalida() => new(CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida,
        "Informe a tolerância de atraso da banca em minutos, a partir de zero, ou deixe em branco.");

    public static DomainError AntecedenciaMinimaDeAvisoInvalida() => new(CadastroDaBancaErrorCodes.AntecedenciaMinimaDeAvisoInvalida,
        "Informe a antecedência mínima do aviso em horas, a partir de zero, ou deixe em branco.");

    public static DomainError BancaEncerrada() => new(CadastroDaBancaErrorCodes.BancaEncerrada, "A banca foi encerrada e não aceita mais mudança.");

    public static DomainError AnaliseNaoAceitaOutraBanca() => new(CadastroDaBancaErrorCodes.AnaliseNaoAceitaOutraBanca,
        "A importação das notas do INEP é feita só pela banca que o edital declara.");

    public static DomainError SegundaInstanciaTemUmaSoBanca() => new(CadastroDaBancaErrorCodes.AnaliseNaoAceitaOutraBanca,
        "A 2ª instância de recurso tem uma só banca em cada fase ou etapa, e esta já tem a sua. Use a banca que já existe; se precisar, mude os dados ou os integrantes dela.");

    public static DomainError AnaliseSemEntrevista() => new(CadastroDaBancaErrorCodes.AnaliseSemEntrevista,
        "O edital não declara entrevista para esta análise.");

    /// <summary>A recusa que diz o que a banca ainda tem por fazer; ao menos uma das quantidades é maior que zero.</summary>
    /// <param name="pessoasSemResultado">Quantas pessoas a banca recebeu e ainda não têm o resultado dela.</param>
    /// <param name="julgamentosSemDecisao">Quantos julgamentos de recurso estão na banca sem decisão.</param>
    /// <param name="reexamesSemConclusao">Quantos recursos têm documento que a banca ainda não reexaminou.</param>
    /// <param name="sessoesMarcadas">Quantas sessões da banca ainda não terminaram.</param>
    public static DomainError BancaComPendencias(int pessoasSemResultado, int julgamentosSemDecisao, int reexamesSemConclusao, int sessoesMarcadas)
    {
        string[] pendencias =
        [
            .. Pendencia(pessoasSemResultado, "pessoa sem resultado", "pessoas sem resultado"),
            .. Pendencia(julgamentosSemDecisao, "julgamento de recurso sem decisão", "julgamentos de recurso sem decisão"),
            .. Pendencia(reexamesSemConclusao, "reexame de recurso sem conclusão", "reexames de recurso sem conclusão"),
            .. Pendencia(sessoesMarcadas, "sessão marcada", "sessões marcadas"),
        ];
        return new(CadastroDaBancaErrorCodes.BancaComPendencias, $"A banca ainda tem {Enumerar(pendencias)}.");
    }

    private static IEnumerable<string> Pendencia(int quantidade, string uma, string varias) =>
        quantidade == 0 ? [] : [$"{quantidade} {(quantidade == 1 ? uma : varias)}"];

    private static string Enumerar(string[] itens) =>
        itens.Length == 1 ? itens[0] : $"{string.Join(", ", itens[..^1])} e {itens[^1]}";

    public static DomainError RevisaoNaoInformada() => new(CadastroDaBancaErrorCodes.RevisaoNaoInformada, "Recarregue a página e tente de novo.");

    public static DomainError Desatualizado() => new(CadastroDaBancaErrorCodes.Desatualizado,
        "Outra pessoa mudou estes dados depois que você abriu a página. Recarregue a página antes de mudar.");
}

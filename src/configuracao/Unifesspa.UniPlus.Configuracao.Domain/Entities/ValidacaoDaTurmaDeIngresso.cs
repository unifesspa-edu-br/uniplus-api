namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere, sem I/O, número, nome, ano, período, total de vagas e identificador do currículo, nessa ordem, e devolve todas
/// as recusas de uma vez. Nenhuma conferência interrompe as outras: ausência e valor fora do limite são recusas do mesmo campo.
/// </summary>
internal sealed class ValidacaoDaTurmaDeIngresso(DeclaracaoDaTurmaDeIngresso declaracao)
{
    internal const int NumeroMinimo = 1;
    internal const int NumeroMaximo = 99;
    internal const int NomeMaxLength = 200;
    internal const int AnoMinimo = 2000;
    internal const int AnoMaximo = 2100;
    internal const int PeriodoMinimo = 1;
    internal const int PeriodoMaximo = 4;
    internal const int TotalDeVagasMinimo = 1;
    internal const int CurriculoMaxLength = 50;

    private readonly List<FieldError> _recusas = [];

    public ConferenciaDosCamposDaTurmaDeIngresso Resolver()
    {
        int? numero = ConferirIntervalo(declaracao.Numero, NumeroMinimo, NumeroMaximo, "numero", "o número da turma", NumeroForaDoIntervalo());
        string? nome = ConferirTexto(declaracao.Nome, NomeMaxLength, "nome", "o nome da turma", TurmaDeIngressoErrorCodes.NomeTamanho);
        int? ano = ConferirIntervalo(declaracao.AnoDeIngresso, AnoMinimo, AnoMaximo, "anoDeIngresso", "o ano de ingresso", AnoDeIngressoInvalido());
        int? periodo = ConferirIntervalo(declaracao.PeriodoDeIngresso, PeriodoMinimo, PeriodoMaximo, "periodoDeIngresso", "o período de ingresso", PeriodoForaDoCalendario());
        int? total = ConferirTotalDeVagas();
        string? curriculo = ConferirTexto(
            declaracao.IdentificadorDoCurriculoNoSistemaAcademico, CurriculoMaxLength, "identificadorDoCurriculoNoSistemaAcademico",
            "o identificador do currículo no sistema acadêmico", TurmaDeIngressoErrorCodes.CurriculoInvalido);

        CamposDaTurmaDeIngresso? campos = (numero, nome, ano, periodo, total, curriculo) is ({ } n, { } nm, { } a, { } p, { } t, { } c)
            ? new(n, nm, a, p, t, c)
            : null;

        return new(_recusas, new(numero, nome, ano, periodo, total), campos);
    }

    private static (string Codigo, string Mensagem) NumeroForaDoIntervalo() =>
        (TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo, $"O número da turma vai de {NumeroMinimo} a {NumeroMaximo}.");

    private static (string Codigo, string Mensagem) AnoDeIngressoInvalido() =>
        (TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido, $"O ano de ingresso vai de {AnoMinimo} a {AnoMaximo}.");

    private static (string Codigo, string Mensagem) PeriodoForaDoCalendario() =>
        (TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario,
            $"O período de ingresso vai de {PeriodoMinimo} a {PeriodoMaximo}, conforme o calendário de 4 períodos do sistema acadêmico.");

    private int? ConferirIntervalo(int? valor, int minimo, int maximo, string campo, string rotulo, (string Codigo, string Mensagem) foraDoIntervalo)
    {
        if (valor is not { } presente)
        {
            Recusar(campo, CodigosDeValidacao.Obrigatorio, Obrigatorio(rotulo));
            return null;
        }

        if (presente < minimo || presente > maximo)
        {
            Recusar(campo, foraDoIntervalo.Codigo, foraDoIntervalo.Mensagem);
            return null;
        }

        return presente;
    }

    private int? ConferirTotalDeVagas()
    {
        if (declaracao.TotalDeVagas is not { } total)
        {
            Recusar("totalDeVagas", CodigosDeValidacao.Obrigatorio, Obrigatorio("o total de vagas"));
            return null;
        }

        if (total < TotalDeVagasMinimo)
        {
            Recusar("totalDeVagas", TurmaDeIngressoErrorCodes.TotalDeVagasInvalido, $"O total de vagas da turma deve ser de no mínimo {TotalDeVagasMinimo}.");
            return null;
        }

        return total;
    }

    // Texto só com espaços vale como ausente; o aceito segue sem espaço nas pontas.
    private string? ConferirTexto(string? valor, int maximo, string campo, string rotulo, string codigoDoTamanho)
    {
        string? aparado = valor?.Trim();
        if (string.IsNullOrEmpty(aparado))
        {
            Recusar(campo, CodigosDeValidacao.Obrigatorio, Obrigatorio(rotulo));
            return null;
        }

        if (aparado.Length > maximo)
        {
            Recusar(campo, codigoDoTamanho, $"{Capitalizar(rotulo)} deve ter no máximo {maximo} caracteres.");
            return null;
        }

        return aparado;
    }

    private static string Obrigatorio(string rotulo) => $"Informe {rotulo}.";

    private static string Capitalizar(string rotulo) => char.ToUpperInvariant(rotulo[0]) + rotulo[1..];

    private void Recusar(string campo, string codigo, string mensagem) =>
        _recusas.Add(new(campo, new DomainError(codigo, mensagem)));
}

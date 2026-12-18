namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Confere cada campo independentemente e conserva os valores aceitos.</summary>
internal sealed class ValidacaoDaTurmaDeIngresso
{
    private readonly List<FieldError> _erros = [];
    public int? Numero { get; private set; }
    public string? Nome { get; private set; }
    public int? Ano { get; private set; }
    public int? Periodo { get; private set; }
    public int? Vagas { get; private set; }
    public string? Curriculo { get; private set; }
    public IReadOnlyList<FieldError> Erros => _erros;

    public ValidacaoDaTurmaDeIngresso(DeclaracaoDaTurmaDeIngresso declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        Numero = ConferirNumero(declaracao.Numero, 1, 99, "numero", TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo);
        Nome = ConferirTexto(declaracao.Nome, 200, "nome", TurmaDeIngressoErrorCodes.NomeTamanho);
        Ano = ConferirNumero(declaracao.AnoDeIngresso, 2000, 2100, "anoDeIngresso", TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido);
        Periodo = ConferirNumero(declaracao.PeriodoDeIngresso, 1, 4, "periodoDeIngresso", TurmaDeIngressoErrorCodes.PeriodoForaDoCalendario);
        Vagas = ConferirNumero(declaracao.TotalDeVagas, 1, int.MaxValue, "totalDeVagas", TurmaDeIngressoErrorCodes.TotalDeVagasInvalido);
        Curriculo = ConferirTexto(declaracao.IdentificadorDoCurriculoNoSistemaAcademico, 50, "identificadorDoCurriculoNoSistemaAcademico", TurmaDeIngressoErrorCodes.CurriculoInvalido);
    }

    private int? ConferirNumero(int? valor, int minimo, int maximo, string campo, string codigo)
    {
        if (valor is null)
        {
            Recusar(campo, CodigosDeValidacao.Obrigatorio, "Informe o valor obrigatório.");
            return null;
        }
        if (valor < minimo || valor > maximo)
        {
            Recusar(campo, codigo, $"Informe um valor entre {minimo} e {maximo}.");
            return null;
        }
        return valor;
    }

    private string? ConferirTexto(string? valor, int maximo, string campo, string codigo)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            Recusar(campo, CodigosDeValidacao.Obrigatorio, "Informe o valor obrigatório.");
            return null;
        }
        string texto = valor.Trim();
        if (texto.Length > maximo)
        {
            Recusar(campo, codigo, $"Informe no máximo {maximo} caracteres.");
            return null;
        }
        return texto;
    }

    private void Recusar(string campo, string codigo, string mensagem) => _erros.Add(new(campo, new DomainError(codigo, mensagem)));
}

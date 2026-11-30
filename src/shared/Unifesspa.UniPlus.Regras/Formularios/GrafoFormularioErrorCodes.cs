namespace Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Códigos de recusa do grafo do formulário, no processo e no modelo.</summary>
public static class GrafoFormularioErrorCodes
{
    public const string DadoDuplicado = "GrafoFormulario.DadoDuplicado";
    public const string OrdemDuplicada = "GrafoFormulario.OrdemDuplicada";
    public const string GrafoComCiclo = "GrafoFormulario.GrafoComCiclo";
    public const string CitaDadoNaoConhecido = "GrafoFormulario.CitaDadoNaoConhecido";
    public const string CitaDadoPosterior = "GrafoFormulario.CitaDadoPosterior";
    public const string CitaAtributoDoCandidato = "GrafoFormulario.CitaAtributoDoCandidato";
    public const string CitaDadoDeMembroForaDoGrupo = "GrafoFormulario.CitaDadoDeMembroForaDoGrupo";
    public const string CitaDadoDeIntegracao = "GrafoFormulario.CitaDadoDeIntegracao";
}

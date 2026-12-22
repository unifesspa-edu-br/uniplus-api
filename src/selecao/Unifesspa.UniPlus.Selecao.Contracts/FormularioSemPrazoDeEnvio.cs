namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Um formulário obrigatório que ficaria sem prazo de envio, e o limite que ele declara e causa isso.</summary>
/// <param name="Titulo">O título do formulário, ou o código quando não há título.</param>
/// <param name="LimiteQueImpede">O limite do prazo que o formulário fixa.</param>
public sealed record FormularioSemPrazoDeEnvio(string Titulo, LimiteDoEnvio LimiteQueImpede);

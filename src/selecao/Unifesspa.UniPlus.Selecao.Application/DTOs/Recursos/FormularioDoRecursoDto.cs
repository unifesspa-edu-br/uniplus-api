namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>O formulário do recurso, na versão do edital que rege o prazo. O prazo que vale é o do recurso, não o do formulário.</summary>
public sealed record FormularioDoRecursoDto(PrazoDeRecursoAbertoDto Prazo, FormularioApresentadoDoProcessoDto Formulario);

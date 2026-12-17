namespace Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Atualiza os atributos editáveis de uma oferta de curso: código, programa, formato
/// pedagógico, regime de funcionamento, regime de turno e turnos, códigos
/// (e-MEC / SGA), teto de vagas, base legal e ato de autorização. <c>CursoId</c>, <c>LocalOfertaId</c> e a unidade ofertante
/// (cópia dos dados, ADR-0061) são <b>imutáveis</b> — mudar curso×local×unidade
/// caracteriza outra oferta; este comando não os aceita. O guard condicional da
/// base legal é revalidado na transição (Regular→Parfor sem base é rejeitado).
/// O ator (<c>updated_by</c>) é carimbado server-side via <c>IUserContext</c>.
/// </summary>
/// <remarks>
/// <c>ProgramaDeOferta</c>, <c>RegimeDeFuncionamento</c> e <c>RegimeDeTurno</c>
/// são <c>string?</c>, não
/// <c>string</c> (ADR-0125): sem valor default, para o schema OpenAPI continuar
/// listando-os como obrigatórios;
/// nulo, para o campo ausente escapar do <c>[ApiController]</c> e chegar à
/// validação de domínio.
/// </remarks>
public sealed record AtualizarOfertaCursoCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Codigo,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: AceitaCodigosDe<ProgramaDeOferta>] string? ProgramaDeOferta,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: AceitaCodigosDe<RegimeDeFuncionamento>] string? RegimeDeFuncionamento,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: AceitaCodigosDe<RegimeDeTurno>] string? RegimeDeTurno,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    [property: AceitaCodigosDe<TurnoOferta>] IReadOnlyList<string?>? Turnos,
    [property: AceitaCodigosDe<FormatoPedagogico>] string? FormatoPedagogico = null,
    string? CodigoEmec = null,
    string? CodigoNoSistemaAcademico = null,
    int? VagasAnuaisAutorizadas = null,
    string? BaseLegal = null,
    string? AtoAutorizacaoMec = null,
    [property: Description("Identificador do curso no sistema acadêmico, que o envio dos novos alunos usa, até 50 caracteres, sem espaços nas pontas e guardado sem interpretação (por exemplo \"2876500\"). Vazio é aceito. O codigoNoSistemaAcademico continua com o código do curso.")]
    string? IdentificadorDoCursoNoSistemaAcademico = null) : ICommand<Result>
{
    /// <summary>O que a gestão declara da oferta, com o código que a identifica para quem a cita.</summary>
    public DeclaracaoDaOfertaDeCurso Declaracao() => new(
        Codigo, ProgramaDeOferta, FormatoPedagogico, RegimeDeFuncionamento, RegimeDeTurno, Turnos,
        CodigoEmec, CodigoNoSistemaAcademico, IdentificadorDoCursoNoSistemaAcademico, VagasAnuaisAutorizadas, BaseLegal, AtoAutorizacaoMec);
}

namespace Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// Uma convocação de quem a unidade vê pelo número da inscrição, sem nome, CPF nem documento. A modalidade é dado
/// interno (ADR-0154): vem para quem tem a permissão dessa classe, e sai sem indicação para quem não a tem (ADR-0153).
/// </summary>
public sealed record ConvocacaoDaChamadaDto(
    Guid Id,
    string NumeroInscricao,
    CursoDaConvocacaoDto Curso,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "ingresso.convocacoes.modalidade_codigo")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? ModalidadeCodigo,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "ingresso.convocacoes.modalidade_nome")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? ModalidadeNome,
    int Posicao,
    CodigoComRotulo<StatusConvocacao> Situacao,
    CodigoComRotulo<TipoDaConvocacao> Tipo)
{
    internal static ConvocacaoDaChamadaDto De(
        ConvocadoDaChamada convocado, string numeroInscricao, IPermissoesDaProjecao permissoes) => new(
        convocado.Id,
        numeroInscricao,
        new CursoDaConvocacaoDto(convocado.OfertaCursoId, convocado.CodigoDaOferta, convocado.NomeDoCurso),
        permissoes.PermitePropriedade<ConvocacaoDaChamadaDto>(nameof(ModalidadeCodigo)) ? convocado.ModalidadeCodigo : null,
        permissoes.PermitePropriedade<ConvocacaoDaChamadaDto>(nameof(ModalidadeNome)) ? convocado.ModalidadeNome : null,
        convocado.Posicao,
        CodigoComRotulo<StatusConvocacao>.De(convocado.Situacao),
        CodigoComRotulo<TipoDaConvocacao>.De(convocado.Tipo));

    // A modalidade da pessoa não pode chegar a log pela representação em texto do registro.
    public override string ToString() => nameof(ConvocacaoDaChamadaDto);
}

/// <summary>O curso da convocação, como o edital que a chamada segue o publicou.</summary>
public sealed record CursoDaConvocacaoDto(Guid OfertaCursoId, string Codigo, string Nome);

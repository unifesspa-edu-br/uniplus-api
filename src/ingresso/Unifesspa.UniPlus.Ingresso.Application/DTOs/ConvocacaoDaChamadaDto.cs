namespace Unifesspa.UniPlus.Ingresso.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;

/// <summary>Uma convocação de quem a unidade vê pelo número da inscrição, sem nome, CPF nem documento.</summary>
public sealed record ConvocacaoDaChamadaDto(
    Guid Id,
    string NumeroInscricao,
    CursoDaConvocacaoDto Curso,
    string ModalidadeCodigo,
    string ModalidadeNome,
    int Posicao,
    CodigoComRotulo<StatusConvocacao> Situacao,
    CodigoComRotulo<TipoDaConvocacao> Tipo)
{
    internal static ConvocacaoDaChamadaDto De(ConvocadoDaChamada convocado, string numeroInscricao) => new(
        convocado.Id,
        numeroInscricao,
        new CursoDaConvocacaoDto(convocado.OfertaCursoId, convocado.CodigoDaOferta, convocado.NomeDoCurso),
        convocado.ModalidadeCodigo,
        convocado.ModalidadeNome,
        convocado.Posicao,
        CodigoComRotulo<StatusConvocacao>.De(convocado.Situacao),
        CodigoComRotulo<TipoDaConvocacao>.De(convocado.Tipo));
}

/// <summary>O curso da convocação, como o edital que a chamada segue o publicou.</summary>
public sealed record CursoDaConvocacaoDto(Guid OfertaCursoId, string Codigo, string Nome);

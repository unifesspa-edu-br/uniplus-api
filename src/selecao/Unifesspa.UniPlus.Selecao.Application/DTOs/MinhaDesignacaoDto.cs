namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Situação da designação no instante da consulta.</summary>
public enum SituacaoDaMinhaDesignacao
{
    /// <summary>A designação foi revogada.</summary>
    [CodigoDeContrato("REVOGADA", "Revogada")]
    Revogada,
    /// <summary>A vigência ainda não começou.</summary>
    [CodigoDeContrato("AINDA_NAO_COMECOU", "Ainda não começou")]
    AindaNaoComecou,
    /// <summary>A vigência terminou.</summary>
    [CodigoDeContrato("ENCERRADA", "Encerrada")]
    Encerrada,
    /// <summary>A pessoa está sendo substituída.</summary>
    [CodigoDeContrato("SUBSTITUIDA", "Substituída")]
    Substituida,
    /// <summary>A designação está em exercício.</summary>
    [CodigoDeContrato("EM_EXERCICIO", "Em exercício")]
    EmExercicio,
}

/// <summary>Processo da designação.</summary>
public sealed record ProcessoDaMinhaDesignacaoDto(Guid Id, string? Nome);
/// <summary>Tipo de análise da banca.</summary>
public sealed record TipoDaMinhaBancaDto(string Codigo, string Nome);
/// <summary>Banca e análise a que a designação pertence.</summary>
public sealed record BancaDaMinhaDesignacaoDto(Guid Id, string Nome, TipoDaMinhaBancaDto TipoDeAnalise, string Fase, string? Etapa);
/// <summary>Portaria que registra a designação.</summary>
public sealed record PortariaDaMinhaDesignacaoDto(string Numero, DateOnly? Data);
/// <summary>Designação da conta autenticada.</summary>
/// <param name="Banca">Nula quando a banca não consta mais do processo.</param>
/// <param name="VigenteAte">Fim da vigência, ou nulo quando não tem fim.</param>
/// <param name="EstaSubstituindo">Indica se a pessoa substitui outra no instante da consulta.</param>
public sealed record MinhaDesignacaoDto(
    Guid DesignacaoId, ProcessoDaMinhaDesignacaoDto Processo, BancaDaMinhaDesignacaoDto? Banca,
    CodigoComRotulo<FuncaoNaBanca> Funcao, CodigoComRotulo<TitularidadeNaBanca> Titularidade,
    PortariaDaMinhaDesignacaoDto Portaria, DateTimeOffset VigenteDe, DateTimeOffset? VigenteAte,
    CodigoComRotulo<SituacaoDaMinhaDesignacao> Situacao, bool EstaSubstituindo);

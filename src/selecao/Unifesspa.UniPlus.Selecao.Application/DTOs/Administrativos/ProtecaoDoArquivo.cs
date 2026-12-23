namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

internal sealed record ProtecaoDoArquivo(ClassificacaoDeProtecao Classificacao, string? BaseLegal)
    : ItemClassificado(NaturezaDoItem.Arquivo, Classificacao, BaseLegal);

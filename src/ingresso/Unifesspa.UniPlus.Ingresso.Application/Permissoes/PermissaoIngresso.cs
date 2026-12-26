namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>Permissões do módulo Ingresso (ADR-0078, ADR-0151).</summary>
[ModuloDePermissoes("ingresso")]
public enum PermissaoIngresso
{
    /// <summary>Publicar chamadas, na unidade que conduz a fase.</summary>
    [Permissao(
        "ingresso:chamadas:publicar",
        "Publicar chamadas",
        "Publicar chamadas e adiar o fim do envio",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ChamadasPublicar = 1,

    /// <summary>Consultar as chamadas publicadas e os adiamentos, na unidade que conduz a fase.</summary>
    [Permissao(
        "ingresso:chamadas:consultar",
        "Consultar chamadas",
        "Consultar as chamadas publicadas e os adiamentos, sem as pessoas convocadas",
        ClassificacaoDeProtecao.Interno,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ChamadasConsultar = 2,

    /// <summary>Consultar quem foi convocado, na unidade que conduz a fase.</summary>
    [Permissao(
        PermissaoDeConsultarConvocados.Codigo,
        PermissaoDeConsultarConvocados.Nome,
        "Consultar número da inscrição, curso, modalidade, posição e situação de cada convocação",
        ClassificacaoDeProtecao.Pessoal,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    ConvocacoesConsultar = 3,

    /// <summary>Consultar o nome e o CPF mascarado de quem é convocado, na unidade que conduz a fase.</summary>
    [Permissao(
        "ingresso:dados-identificadores:consultar",
        "Consultar nome e CPF mascarado dos convocados",
        "Ver o nome e o CPF mascarado de quem a chamada convoca. Exige também consultar os convocados.",
        ClassificacaoDeProtecao.Identificador,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 7º, III",
        Natureza = NaturezaDoItem.Dado,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosIdentificadoresConsultar = 4,

    /// <summary>Consultar se quem é convocado pediu o FADA, na unidade que conduz a fase.</summary>
    [Permissao(
        "ingresso:dados-sensiveis:consultar",
        "Consultar pedido do FADA dos convocados",
        "Ver se quem a chamada convoca pediu o Fator de Atenuação das Desigualdades de Acesso (FADA). Exige também consultar os convocados.",
        ClassificacaoDeProtecao.Sensivel,
        BaseLegal = "Lei nº 13.709/2018 (LGPD), art. 11, II, a",
        Natureza = NaturezaDoItem.Dado,
        EscopoContextoObrigatorio = [CamposDeContexto.UnidadeProprietariaId])]
    DadosSensiveisConsultar = 5,
}

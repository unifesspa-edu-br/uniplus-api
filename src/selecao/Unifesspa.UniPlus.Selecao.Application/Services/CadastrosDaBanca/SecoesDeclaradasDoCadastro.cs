namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Monta, por formulário e seção, o que a pessoa candidata declarou e a etapa analisa, com o texto da versão que a chamada segue. O
/// número de documento sai mascarado, pela mesma regra da consulta administrativa da inscrição.
/// </summary>
internal static class SecoesDeclaradasDoCadastro
{
    private const string NomeDoMembroDaFamilia = "NOME_MEMBRO_FAMILIA";

    internal static IReadOnlyList<SecaoDeclaradaDto> Montar(ConfiguracaoVigente versao, DadosAnalisadosLidos lidos)
    {
        DadosAnalisadosLidos aMostrar = lidos with { Respostas = lidos.Respostas.Sem(NomesECpfs(versao.Configuracao.Coleta.Campos)) };
        return [.. versao.Configuracao.Coleta.Formularios.SelectMany(formulario => DoFormulario(versao, formulario, aMostrar))];
    }

    // O nome e o CPF, da pessoa candidata ou de outra, não são mostrados à banca, nem mascarados, ainda que uma condição do edital os cite.
    private static HashSet<string> NomesECpfs(IEnumerable<DadoColetado> campos) => campos.Where(EhNomeOuCpf)
        .Select(static campo => campo.DadoCodigo).ToHashSet(StringComparer.Ordinal);

    private static bool EhNomeOuCpf(DadoColetado campo) => ConjuntoBasicoDaInscricao.EhCpf(campo.DadoCodigo, campo.Formato)
        || PreferenciaDoNome.CodigosDosNomes.Contains(campo.DadoCodigo)
        || string.Equals(campo.DadoCodigo, NomeDoMembroDaFamilia, StringComparison.Ordinal)
        || string.Equals(campo.Formato, FormatoTexto.NomePessoa.Codigo(), StringComparison.Ordinal);

    private static IEnumerable<SecaoDeclaradaDto> DoFormulario(ConfiguracaoVigente versao, FormularioProcesso formulario, DadosAnalisadosLidos lidos) =>
        ItensDaInscricao.Secoes(lidos.Respostas.DoCandidato, lidos.Respostas.PorGrupo, DadosDaVersao.DosFormularios(versao.Lida, [formulario]),
                podeRevelar: false, FormaDoIdentificador.Mascarado)
            .Select(secao => new SecaoDeclaradaDto(formulario.Codigo.Valor, secao.Codigo, secao.Titulo,
                lidos.ComoAparecem(secao.Itens), [.. secao.Grupos.Select(grupo => Grupo(grupo, lidos))]));

    private static GrupoDeclaradoDto Grupo(GrupoDaInscricaoDto grupo, DadosAnalisadosLidos lidos) => new(grupo.Codigo, grupo.Rotulo,
        [.. grupo.Ocorrencias.Select(pessoa => new OcorrenciaDeclaradaDto(
            pessoa.Id, lidos.Rotulos[(grupo.Codigo, pessoa.Id)], lidos.ComoAparecem(pessoa.Itens)))]);
}

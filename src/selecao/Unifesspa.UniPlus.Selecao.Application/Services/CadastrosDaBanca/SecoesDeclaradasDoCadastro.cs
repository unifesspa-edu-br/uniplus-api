namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Monta, por formulário e seção, o que a pessoa candidata declarou e a etapa analisa, com o texto da versão que a chamada segue. O nome e
/// o número de documento saem por extenso, e o CPF, como em <see cref="CpfNoCadastro"/>.
/// </summary>
internal static class SecoesDeclaradasDoCadastro
{
    internal static IReadOnlyList<SecaoDeclaradaDto> Montar(ConfiguracaoVigente versao, DadosAnalisadosLidos lidos) =>
        [.. versao.Configuracao.Coleta.Formularios.SelectMany(formulario => DoFormulario(versao, formulario, lidos))];

    private static IEnumerable<SecaoDeclaradaDto> DoFormulario(ConfiguracaoVigente versao, FormularioProcesso formulario, DadosAnalisadosLidos lidos) =>
        ItensDaInscricao.Secoes(lidos.Respostas.DoCandidato, lidos.Respostas.PorGrupo, DadosDaVersao.DosFormularios(versao.Lida, [formulario]),
                podeRevelar: false, FormaDoIdentificador.CadastroDaBanca)
            .Select(secao => new SecaoDeclaradaDto(formulario.Codigo.Valor, secao.Codigo, secao.Titulo,
                lidos.ComoAparecem(secao.Itens), [.. secao.Grupos.Select(grupo => Grupo(grupo, lidos))]));

    private static GrupoDeclaradoDto Grupo(GrupoDaInscricaoDto grupo, DadosAnalisadosLidos lidos) => new(grupo.Codigo, grupo.Rotulo,
        [.. grupo.Ocorrencias.Select(pessoa => new OcorrenciaDeclaradaDto(
            pessoa.Id, lidos.Rotulos[(grupo.Codigo, pessoa.Id)], lidos.ComoAparecem(pessoa.Itens)))]);
}

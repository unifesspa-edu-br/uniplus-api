namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class ProtecaoDaIdadeNaFamilia
{
    internal static bool Permite(string codigo, GrupoDoProcesso grupo, OcorrenciaDeGrupoInscricao pessoa,
        bool candidataUnica, DadosDaVersao dados, IPermissoesDaProjecao decisoes)
    {
        if (!IdadeDoMembro.EhCalculado(codigo)) return true;
        if (!dados.Derivados.TryGetValue(codigo, out DadoDoProcesso? derivado) || !Permitido(derivado, decisoes)) return false;
        bool membro = Permitido(grupo.Subitens, IdadeDoMembro.Nascimento, decisoes);
        if (!grupo.IncluiCandidato) return membro;
        bool candidata = Permitido(dados.Coletados, "DATA_NASCIMENTO", decisoes);
        return FonteDaPessoa(grupo, pessoa, candidataUnica) switch
        {
            FonteDoNascimento.Candidata => candidata,
            FonteDoNascimento.Membro => membro,
            _ => candidata && membro,
        };
    }

    private static bool Permitido(IReadOnlyDictionary<string, DadoDoProcesso> campos, string codigo, IPermissoesDaProjecao decisoes) =>
        campos.TryGetValue(codigo, out DadoDoProcesso? campo) && Permitido(campo, decisoes);

    private static bool Permitido(DadoDoProcesso dado, IPermissoesDaProjecao decisoes) =>
        decisoes.ItemSai(new ProtecaoDoDado(dado.Classificacao, dado.BaseLegal));

    private static FonteDoNascimento FonteDaPessoa(GrupoDoProcesso grupo, OcorrenciaDeGrupoInscricao pessoa,
        bool candidataUnica)
    {
        if (!candidataUnica) return FonteDoNascimento.Indeterminada;
        if (!grupo.Subitens.TryGetValue(CandidatoComoMembro.DadoParentesco, out DadoDoProcesso? parentesco)) return FonteDoNascimento.Indeterminada;
        if (!pessoa.Respostas.TryGetValue(CandidatoComoMembro.DadoParentesco, out JsonElement resposta) || resposta.ValueKind != JsonValueKind.String)
            return FonteDoNascimento.Indeterminada;
        string? codigo = resposta.GetString();
        if (codigo == CandidatoComoMembro.ProprioCandidato) return FonteDoNascimento.Candidata;
        return codigo is not null && parentesco.Opcoes.ContainsKey(codigo) ? FonteDoNascimento.Membro : FonteDoNascimento.Indeterminada;
    }

    private enum FonteDoNascimento { Indeterminada, Candidata, Membro }
}

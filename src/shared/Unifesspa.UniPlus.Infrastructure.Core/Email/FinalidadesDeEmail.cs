namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Collections.Frozen;

internal static class FinalidadesDeEmail
{
    private static readonly FrozenSet<string> Conhecidas = new[]
    {
        "perfil.permissoes_removidas",
        "perfil.versao_cancelada_pela_remocao",
        "perfil.aprovacoes_descartadas",
        "perfil.revisao_das_concessoes_aberta",
        "perfil.revisao_das_concessoes_faltam_48_horas",
        "perfil.revisao_das_concessoes_faltam_24_horas",
        "perfil.concessao_retida_na_migracao",
        "perfil.perfil_suspenso",
        "perfil.permissao_reclassificada",
        "perfil.escopo_da_permissao_alterado",
        "perfil.divergencia_da_governanca",
        "perfil.versao_pendente_apta",
        "perfil.migracoes_aguardando_protecao_de_dados",
        "perfil.decisoes_enviadas_com_recusas",
        "perfil.concessao_migrada",
        "perfil.concessao_revogada",
        "perfil.revogacoes_na_migracao",
        "perfil.versao_encerrada",
        "perfil.advertencia_de_fim_da_migracao",
        "perfil.pedido_devolvido_pela_revisao",
        "perfil.pedido_devolvido_por_termo_exigido",
        "perfil.providencia_solicitada",
        "perfil.providencia_respondida",
        "perfil.providencia_atendida",
        "perfil.concessao_revogada_no_atendimento",
        "pedido.aceite_pendente",
        "pedido.fila_do_gestor",
        "pedido.fila_da_protecao_de_dados",
        "pedido.aprovado",
        "pedido.recusado",
        "pedido.cancelado",
        "pedido.aceite_do_termo_pendente",
        "catalogo.protecao.solicitacao",
        "catalogo.protecao.solicitacao.manifestacao",
        "catalogo.protecao.aceite",
        "instalacao.codigo",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static bool Reconhece(string? finalidade) => finalidade is not null && Conhecidas.Contains(finalidade);
}

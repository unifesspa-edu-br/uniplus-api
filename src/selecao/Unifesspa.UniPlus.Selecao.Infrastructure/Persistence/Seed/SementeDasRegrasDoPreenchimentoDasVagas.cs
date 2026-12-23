namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class SementeDasRegrasDoPreenchimentoDasVagas
{
    internal static IReadOnlyList<RegraCatalogoSeedItem> Itens { get; } =
    [
        new(Guid.Parse("d0a00000-0000-7000-8000-000000000042"), RegraDeOcupacaoDasVagas.Lei12711.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraOcupacaoVagas,
            """{"ordem_de_ocupacao":["AC","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI"]}""",
            """["cada modalidade aparece uma única vez","a ordem cobre exatamente as modalidades da distribuição","o Quadro 3 do edital não é ordem de ocupação"]""", "Portaria Normativa MEC nº 18/2012, art. 14, § 3º (red. Portarias Normativas MEC nº 2.027/2023 e nº 1.127/2024)"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000043"), RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraOcupacaoVagas,
            """{"ordem_de_ocupacao":["AC","AC_PCD","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI"]}""",
            """["cada modalidade aparece uma única vez","a ordem cobre exatamente as modalidades da distribuição","o Quadro 3 do edital não é ordem de ocupação"]""", "Portaria Normativa MEC nº 18/2012, art. 14, § 3º (red. Portarias Normativas MEC nº 2.027/2023 e nº 1.127/2024); AC_PCD logo depois da ampla concorrência, por definição do CEPS e da CGA em 17/12/2026"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000044"), RegraDeOcupacaoDasVagas.ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraOcupacaoVagas,
            """{"ordem_de_ocupacao":["AC","AC_PCD"]}""",
            """["cada modalidade aparece uma única vez","a ordem cobre exatamente as modalidades da distribuição","o Quadro 3 do edital não é ordem de ocupação"]""", "Portaria Normativa MEC nº 18/2012, art. 14, § 3º (red. Portarias Normativas MEC nº 2.027/2023 e nº 1.127/2024); AC_PCD logo depois da ampla concorrência, por definição do CEPS e da CGA em 17/12/2026"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000045"), RegraDeOcupacaoDasVagas.PorAcrescimoIndigenaEQuilombola.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraOcupacaoVagas,
            """{"ordem_de_ocupacao":["AC_I","AC_Q"]}""",
            """["cada modalidade aparece uma única vez","a ordem cobre exatamente as modalidades da distribuição","o Quadro 3 do edital não é ordem de ocupação"]""", "Definição do CEPS e da CGA em 17/12/2026 (ordem de ocupação do conjunto por acréscimo: AC_I e AC_Q)"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000046"), RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraOcupacaoVagas,
            """{"ordem_de_ocupacao":null}""",
            """["cada modalidade aparece uma única vez","a ordem é declarada pelo processo e cobre exatamente as modalidades ofertadas","o Quadro 3 do edital não é ordem de ocupação"]""", "Ordem declarada pelo processo, no edital"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000047"), RegraDoQuadroDeRemanejamento.Lei12711.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraQuadroRemanejamento,
            """{"quadro_de_remanejamento":[{"modalidade":"AC"},{"modalidade":"LI_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","AC"]},{"modalidade":"LI_PCD","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_EP","AC"]},{"modalidade":"LI_Q","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_PCD","LI_EP","AC"]},{"modalidade":"LI_PPI","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PCD","destinos":["LB_PPI","LB_Q","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_Q","destinos":["LB_PPI","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PPI","destinos":["LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]}]}""",
            """["cada modalidade aparece em exatamente uma linha","os destinos não se repetem e são diferentes da própria modalidade","todo destino pertence ao conjunto de modalidades","o último destino de cada linha das cotas da lei é AC"]""", "Portaria MEC nº 704/2025 (DOU 20/10/2025, Seção 1, p. 36-37), art. 2º e Anexo — insere o art. 20-A na Portaria Normativa MEC nº 21/2012; Lei 12.711/2012 art. 3º §1º (red. Lei 14.723/2023)"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000048"), RegraDoQuadroDeRemanejamento.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraQuadroRemanejamento,
            """{"quadro_de_remanejamento":[{"modalidade":"AC"},{"modalidade":"AC_PCD","destinos":["AC"]},{"modalidade":"LI_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","AC"]},{"modalidade":"LI_PCD","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_EP","AC"]},{"modalidade":"LI_Q","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_PCD","LI_EP","AC"]},{"modalidade":"LI_PPI","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PCD","destinos":["LB_PPI","LB_Q","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_Q","destinos":["LB_PPI","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},{"modalidade":"LB_PPI","destinos":["LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]}]}""",
            """["cada modalidade aparece em exatamente uma linha","os destinos não se repetem e são diferentes da própria modalidade","todo destino pertence ao conjunto de modalidades","o último destino de cada linha das cotas da lei é AC"]""", "Portaria MEC nº 704/2025 (DOU 20/10/2025, Seção 1, p. 36-37), art. 2º e Anexo — insere o art. 20-A na Portaria Normativa MEC nº 21/2012; Lei 12.711/2012 art. 3º §1º (red. Lei 14.723/2023); Res. CONSEPE 967/2026, art. 1º (AC_PCD com destino AC)"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000049"), RegraDoQuadroDeRemanejamento.ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraQuadroRemanejamento,
            """{"quadro_de_remanejamento":[{"modalidade":"AC"},{"modalidade":"AC_PCD","destinos":["AC"]}]}""",
            """["cada modalidade aparece em exatamente uma linha","os destinos não se repetem e são diferentes da própria modalidade","todo destino pertence ao conjunto de modalidades"]""", "Portaria MEC nº 704/2025 (DOU 20/10/2025, Seção 1, p. 36-37), art. 2º e Anexo — insere o art. 20-A na Portaria Normativa MEC nº 21/2012; Lei 12.711/2012 art. 3º §1º (red. Lei 14.723/2023); Res. CONSEPE 967/2026, art. 1º (AC_PCD com destino AC)"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000050"), RegraDoQuadroDeRemanejamento.PorAcrescimoIndigenaEQuilombola.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraQuadroRemanejamento,
            """{"quadro_de_remanejamento":[{"modalidade":"AC_I","destinos":["AC_Q"]},{"modalidade":"AC_Q","destinos":["AC_I"]}]}""",
            """["cada modalidade aparece em exatamente uma linha","os destinos não se repetem e são diferentes da própria modalidade","todo destino pertence ao conjunto de modalidades"]""", "Res. CONSEPE 967/2026, art. 2º, I e II; AC_I e AC_Q remanejam somente entre si (UNI-REQ-0141)"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000051"), RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraQuadroRemanejamento,
            """{"quadro_de_remanejamento":null}""",
            """["cada modalidade aparece em exatamente uma linha","os destinos não se repetem e são diferentes da própria modalidade","todo destino pertence ao conjunto de modalidades","cada linha corresponde à regra de remanejamento do cadastro da modalidade ofertada"]""", "Regra de remanejamento do cadastro da modalidade ofertada"),
        new(Guid.Parse("d0a00000-0000-7000-8000-000000000052"), RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), RegraCatalogoSeed.VersaoV2, TipoRegra.RegraOcupacaoVagas,
            """{"ordem_de_ocupacao":["AC","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI","AC_PCD"]}""",
            """["cada modalidade aparece uma única vez","a ordem cobre exatamente as modalidades da distribuição","o Quadro 3 do edital não é ordem de ocupação"]""", "Portaria Normativa MEC nº 18/2012, art. 14, § 3º, na redação da Portaria MEC nº 1.127/2024, para a ordem das cotas federais. Resolução CONSEPE nº 967/2026, art. 1º, para a reserva institucional AC_PCD. Decisão do CEPS de 21/12/2026, para a ocupação da AC_PCD após as cotas federais."),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000053"), RegraDoMomentoDoRemanejamento.NaHora.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraMomentoRemanejamento,
            """{}""",
            """["a vaga sem candidato é remanejada antes de passar à modalidade seguinte","os destinos são tentados na ordem do quadro de remanejamento do processo"]""", "Decisão do CEPS de 21/12/2026: a vaga sem candidato é remanejada pelo quadro antes de passar à modalidade seguinte."),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000054"), RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), RegraCatalogoSeed.VersaoV2, TipoRegra.RegraOrdemAlocacao,
            """{}""",
            """["processam-se as 1ªs opções de todos os cursos, cada vaga na própria modalidade","a vaga que sobra é oferecida à 2ª opção, na mesma modalidade, com a mesma ordem de ocupação e de classificação da 1ª opção","ninguém classificado na 1ª opção perde a vaga","o remanejamento só alcança a vaga que sobra depois das duas opções, no momento declarado pelo processo","quem não é classificado em nenhuma opção vai à lista de espera do curso que indicou, com a 1ª opção antes da 2ª"]""",
            "UNI-REQ-0045, processamento da 1ª opção antes da 2ª; ordem declarada pelo processo no edital"),

        new(Guid.Parse("d0a00000-0000-7000-8000-000000000055"), RegraDoMomentoDoRemanejamento.DepoisDaSegundaOpcao.Codigo(), RegraCatalogoSeed.VersaoV1, TipoRegra.RegraMomentoRemanejamento,
            """{}""",
            """["a vaga só é remanejada depois de oferecida às duas opções, em todos os cursos","a vaga remanejada é oferecida primeiro às pessoas de 1ª opção e depois às de 2ª","os destinos são tentados na ordem do quadro de remanejamento do processo"]""",
            "UNI-REQ-0045, processamento da 1ª opção antes da 2ª; ordem declarada pelo processo no edital"),
    ];
}

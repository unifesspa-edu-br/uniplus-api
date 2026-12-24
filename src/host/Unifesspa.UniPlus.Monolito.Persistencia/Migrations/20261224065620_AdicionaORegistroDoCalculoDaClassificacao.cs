using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaORegistroDoCalculoDaClassificacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "calculos_da_classificacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do cálculo."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo calculado."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão publicada da configuração que o cálculo leu."),
                    item_do_edital = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false, comment: "Chave do item do edital que publicará o resultado, estável entre as versões."),
                    ciclo_do_item = table.Column<int>(type: "integer", nullable: false, comment: "Ciclo de divulgação do item do edital, a partir de 1."),
                    numero_do_calculo = table.Column<int>(type: "integer", nullable: false, comment: "Número do cálculo no mesmo item e ciclo, a partir de 1; o maior é o mais recente."),
                    versao_do_calculo = table.Column<int>(type: "integer", nullable: false, comment: "Versão da forma de calcular usada pelo sistema, a partir de 1."),
                    situacao = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, comment: "Como o cálculo terminou. Códigos: CONCLUIDO, INTERROMPIDO_POR_EMPATE."),
                    resumo_das_entradas = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "SHA-256, em hexadecimal, dos dados que o cálculo leu."),
                    resumo_do_resultado = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "SHA-256, em hexadecimal, do resultado; igual em dois cálculos com o mesmo resultado."),
                    calculado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do cálculo."),
                    calculado_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem pediu o cálculo."),
                    calculado_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem pediu o cálculo, no momento do pedido.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_calculos_da_classificacao", x => x.id);
                    table.CheckConstraint("ck_calculos_da_classificacao_ciclo", "ciclo_do_item >= 1");
                    table.CheckConstraint("ck_calculos_da_classificacao_numero", "numero_do_calculo >= 1");
                    table.CheckConstraint("ck_calculos_da_classificacao_resumo_das_entradas", "resumo_das_entradas ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_calculos_da_classificacao_resumo_do_resultado", "resumo_do_resultado ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_calculos_da_classificacao_situacao", "situacao IN ('CONCLUIDO', 'INTERROMPIDO_POR_EMPATE')");
                    table.CheckConstraint("ck_calculos_da_classificacao_versao_do_calculo", "versao_do_calculo >= 1");
                    table.ForeignKey(
                        name: "fk_calculos_da_classificacao_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_calculos_da_classificacao_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Cálculos da classificação do processo inteiro, cada um para um item do edital. Só recebe linhas: calcular de novo cria outro cálculo.");

            migrationBuilder.CreateTable(
                name: "inscricoes_no_calculo",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que participa de alguma oferta de curso."),
                    sentido = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, comment: "Desfavorável só para quem foi eliminado em todas as ofertas de curso em que participa. Códigos: FAVORAVEL, DESFAVORAVEL."),
                    resumo_da_situacao = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "SHA-256, em hexadecimal, da situação da inscrição; igual em dois cálculos em que ela não mudou."),
                    tem_vaga = table.Column<bool>(type: "boolean", nullable: false, comment: "Se a inscrição ocupou vaga em alguma oferta de curso.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inscricoes_no_calculo", x => new { x.calculo_id, x.inscricao_id });
                    table.CheckConstraint("ck_inscricoes_no_calculo_resumo", "resumo_da_situacao ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_inscricoes_no_calculo_sentido", "sentido IN ('FAVORAVEL', 'DESFAVORAVEL')");
                    table.CheckConstraint("ck_inscricoes_no_calculo_vaga", "NOT tem_vaga OR sentido = 'FAVORAVEL'");
                    table.ForeignKey(
                        name: "fk_inscricoes_no_calculo_calculo",
                        column: x => x.calculo_id,
                        principalSchema: "selecao",
                        principalTable: "calculos_da_classificacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_inscricoes_no_calculo_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "O que um cálculo da classificação concluiu sobre cada inscrição, juntando as ofertas de curso que ela escolheu. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "ofertas_do_calculo",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso, guardada por valor: ela pertence à versão publicada."),
                    situacao = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, comment: "Até onde as vagas da oferta foram preenchidas. Códigos: CONCLUIDA, INTERROMPIDA_POR_EMPATE, DEPENDE_DE_OUTRA_OFERTA.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ofertas_do_calculo", x => new { x.calculo_id, x.oferta_curso_origem_id });
                    table.CheckConstraint("ck_ofertas_do_calculo_situacao", "situacao IN ('CONCLUIDA', 'INTERROMPIDA_POR_EMPATE', 'DEPENDE_DE_OUTRA_OFERTA')");
                    table.ForeignKey(
                        name: "fk_ofertas_do_calculo_calculo",
                        column: x => x.calculo_id,
                        principalSchema: "selecao",
                        principalTable: "calculos_da_classificacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Ofertas de curso de um cálculo da classificação, inclusive as que ninguém escolheu. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "participacoes_na_classificacao",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que participa da classificação."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso que a pessoa escolheu."),
                    numero_da_opcao = table.Column<short>(type: "smallint", nullable: false, comment: "Ordem da opção de curso na inscrição: 1 para a primeira, 2 para a segunda."),
                    modalidades = table.Column<string[]>(type: "character varying(60)[]", nullable: false, comment: "Códigos das modalidades em que a pessoa concorria na oferta quando o cálculo foi feito, em ordem alfabética."),
                    situacao = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, comment: "Se a pessoa concorre na oferta ou foi eliminada nela. Códigos: CLASSIFICAVEL, ELIMINADA."),
                    nota_final = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true, comment: "Nota final, já com o acréscimo e na precisão do edital; vazia para quem foi eliminado."),
                    nota_sem_acrescimo = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true, comment: "Nota final sem o acréscimo do Fator de Atenuação das Desigualdades de Acesso; vazia para quem foi eliminado."),
                    acrescimo_aplicado = table.Column<bool>(type: "boolean", nullable: true, comment: "Se a nota final tem o acréscimo do Fator de Atenuação das Desigualdades de Acesso; vazio para quem foi eliminado."),
                    posicao = table.Column<int>(type: "integer", nullable: true, comment: "Posição na oferta, com a primeira e a segunda opção numeradas juntas. Não indica vaga. Vazia para quem foi eliminado."),
                    empate_sem_criterio = table.Column<int>(type: "integer", nullable: true, comment: "Número do empate que nenhum critério do edital resolve, igual para todas as pessoas empatadas; vazio sem empate."),
                    criterio_desempate_ordem = table.Column<int>(type: "integer", nullable: true, comment: "Ordem, no edital, do critério de desempate que separou a pessoa da posição anterior; vazia quando nenhum critério as separou."),
                    criterio_desempate_codigo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true, comment: "Código da regra do critério que desempatou. Pode revelar a idade ou outra condição da pessoa."),
                    criterio_desempate_versao = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true, comment: "Versão da regra do critério que desempatou."),
                    criterio_desempate_area = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, comment: "Área do ENEM que separou as duas pessoas; vazia quando a regra não compara as áreas."),
                    em_disputa_pela_ultima_vaga = table.Column<bool>(type: "boolean", nullable: false, comment: "Se a pessoa disputa a última vaga com quem empatou. Junto da modalidade em disputa, revela a cota da pessoa.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_participacoes_na_classificacao", x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id });
                    table.CheckConstraint("ck_participacoes_na_classificacao_classificavel", "situacao <> 'CLASSIFICAVEL' OR num_nulls(nota_final, nota_sem_acrescimo, acrescimo_aplicado, posicao) = 0");
                    table.CheckConstraint("ck_participacoes_na_classificacao_criterio_area", "(criterio_desempate_area IS NOT NULL) = (criterio_desempate_codigo IS NOT DISTINCT FROM 'DESEMPATE_MAIOR_NOTA_AREA_ENEM')");
                    table.CheckConstraint("ck_participacoes_na_classificacao_criterio_completo", "num_nulls(criterio_desempate_ordem, criterio_desempate_codigo, criterio_desempate_versao) IN (0, 3)");
                    table.CheckConstraint("ck_participacoes_na_classificacao_criterio_posicao", "COALESCE(posicao, 1) > 1 OR num_nonnulls(criterio_desempate_ordem, criterio_desempate_codigo, criterio_desempate_versao, criterio_desempate_area) = 0");
                    table.CheckConstraint("ck_participacoes_na_classificacao_disputa", "NOT em_disputa_pela_ultima_vaga OR empate_sem_criterio IS NOT NULL");
                    table.CheckConstraint("ck_participacoes_na_classificacao_eliminada", "situacao <> 'ELIMINADA' OR (num_nonnulls(nota_final, nota_sem_acrescimo, acrescimo_aplicado, posicao, empate_sem_criterio) = 0 AND NOT em_disputa_pela_ultima_vaga)");
                    table.CheckConstraint("ck_participacoes_na_classificacao_empate", "empate_sem_criterio >= 1");
                    table.CheckConstraint("ck_participacoes_na_classificacao_modalidades", "cardinality(modalidades) >= 1");
                    table.CheckConstraint("ck_participacoes_na_classificacao_notas", "nota_final >= 0 AND nota_sem_acrescimo >= 0");
                    table.CheckConstraint("ck_participacoes_na_classificacao_opcao", "numero_da_opcao >= 1");
                    table.CheckConstraint("ck_participacoes_na_classificacao_posicao", "posicao >= 1");
                    table.CheckConstraint("ck_participacoes_na_classificacao_situacao", "situacao IN ('CLASSIFICAVEL', 'ELIMINADA')");
                    table.ForeignKey(
                        name: "fk_participacoes_na_classificacao_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_participacoes_na_classificacao_oferta",
                        columns: x => new { x.calculo_id, x.oferta_curso_origem_id },
                        principalSchema: "selecao",
                        principalTable: "ofertas_do_calculo",
                        principalColumns: new[] { "calculo_id", "oferta_curso_origem_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "O resultado de cada inscrição em cada oferta de curso que escolheu, em um cálculo da classificação. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "vagas_da_oferta_no_calculo",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso."),
                    modalidade = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da modalidade a que as vagas pertencem."),
                    ofertadas = table.Column<int>(type: "integer", nullable: false, comment: "Vagas ofertadas na modalidade: a soma das outras quatro quantidades."),
                    preenchidas = table.Column<int>(type: "integer", nullable: false, comment: "Vagas da modalidade ocupadas, inclusive por quem concorre em outra."),
                    sem_candidato = table.Column<int>(type: "integer", nullable: false, comment: "Vagas que ninguém ocupou, depois do remanejamento."),
                    em_disputa = table.Column<int>(type: "integer", nullable: false, comment: "Vagas disputadas por pessoas empatadas sem critério que as separe."),
                    nao_calculadas = table.Column<int>(type: "integer", nullable: false, comment: "Vagas que dependem de uma disputa ainda sem decisão, neste curso ou em outro."),
                    modalidade_utilizada_na_disputa = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true, comment: "Modalidade pela qual as pessoas empatadas concorrem às vagas em disputa; vazia sem disputa.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vagas_da_oferta_no_calculo", x => new { x.calculo_id, x.oferta_curso_origem_id, x.modalidade });
                    table.CheckConstraint("ck_vagas_da_oferta_no_calculo_em_disputa", "em_disputa = 0 OR (sem_candidato = 0 AND nao_calculadas = 0)");
                    table.CheckConstraint("ck_vagas_da_oferta_no_calculo_modalidade_da_disputa", "(em_disputa > 0) = (modalidade_utilizada_na_disputa IS NOT NULL)");
                    table.CheckConstraint("ck_vagas_da_oferta_no_calculo_nao_calculadas", "nao_calculadas = 0 OR (sem_candidato = 0 AND em_disputa = 0)");
                    table.CheckConstraint("ck_vagas_da_oferta_no_calculo_quantidades", "ofertadas >= 0 AND preenchidas >= 0 AND sem_candidato >= 0 AND em_disputa >= 0 AND nao_calculadas >= 0");
                    table.CheckConstraint("ck_vagas_da_oferta_no_calculo_soma", "ofertadas = preenchidas + sem_candidato + em_disputa + nao_calculadas");
                    table.ForeignKey(
                        name: "fk_vagas_da_oferta_no_calculo_oferta",
                        columns: x => new { x.calculo_id, x.oferta_curso_origem_id },
                        principalSchema: "selecao",
                        principalTable: "ofertas_do_calculo",
                        principalColumns: new[] { "calculo_id", "oferta_curso_origem_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "O que aconteceu com as vagas de cada modalidade da oferta em um cálculo da classificação. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "edicoes_comparadas_na_nota",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que indicou a edição."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso cujos pesos deram a nota."),
                    etapa_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Etapa do ENEM na versão publicada, guardada por valor."),
                    edicao_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da edição do ENEM."),
                    situacao = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, comment: "O que o cálculo apurou da edição. Códigos: VALIDA, ELIMINADA, SEM_RESULTADO."),
                    valor_comparado = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true, comment: "Valor usado para comparar as edições entre si; vazio só na edição sem resultado."),
                    valor_sem_acrescimo = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true, comment: "Valor da edição sem o acréscimo do Fator de Atenuação das Desigualdades de Acesso; vazio só na edição sem resultado."),
                    nota_redacao = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: true, comment: "Nota de Redação usada no cálculo; vazia só na edição sem resultado."),
                    situacao_redacao = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true, comment: "Se a pessoa fez a prova de Redação; vazia só na edição sem resultado. Códigos: PRESENTE, AUSENTE."),
                    nota_ciencias_da_natureza = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: true, comment: "Nota de Ciências da Natureza usada no cálculo; vazia só na edição sem resultado."),
                    situacao_ciencias_da_natureza = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true, comment: "Se a pessoa fez a prova de Ciências da Natureza; vazia só na edição sem resultado. Códigos: PRESENTE, AUSENTE."),
                    nota_ciencias_humanas = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: true, comment: "Nota de Ciências Humanas usada no cálculo; vazia só na edição sem resultado."),
                    situacao_ciencias_humanas = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true, comment: "Se a pessoa fez a prova de Ciências Humanas; vazia só na edição sem resultado. Códigos: PRESENTE, AUSENTE."),
                    nota_linguagens = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: true, comment: "Nota de Linguagens usada no cálculo; vazia só na edição sem resultado."),
                    situacao_linguagens = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true, comment: "Se a pessoa fez a prova de Linguagens; vazia só na edição sem resultado. Códigos: PRESENTE, AUSENTE."),
                    nota_matematica = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: true, comment: "Nota de Matemática usada no cálculo; vazia só na edição sem resultado."),
                    situacao_matematica = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true, comment: "Se a pessoa fez a prova de Matemática; vazia só na edição sem resultado. Códigos: PRESENTE, AUSENTE."),
                    faltou_a_redacao = table.Column<bool>(type: "boolean", nullable: false, comment: "Se o zero da Redação vem da ausência nessa prova, e não de uma nota obtida."),
                    usada = table.Column<bool>(type: "boolean", nullable: false, comment: "Se a nota da participação é a desta edição."),
                    motivo_da_escolha = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, comment: "Por que a edição foi a usada; vazio nas demais. Códigos: SO_UMA_EDICAO_VALIDA, MAIOR_NOTA, DESEMPATE_POR_AREA, EDICAO_MAIS_RECENTE."),
                    area_do_desempate = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, comment: "Área do ENEM que decidiu a escolha; vazia quando o motivo não é o desempate por área.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_edicoes_comparadas_na_nota", x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id, x.etapa_id, x.edicao_codigo });
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_area", "(area_do_desempate IS NOT NULL) = (motivo_da_escolha IS NOT DISTINCT FROM 'DESEMPATE_POR_AREA')");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_areas", "num_nonnulls(nota_redacao, situacao_redacao, nota_ciencias_da_natureza, situacao_ciencias_da_natureza, nota_ciencias_humanas, situacao_ciencias_humanas, nota_linguagens, situacao_linguagens, nota_matematica, situacao_matematica) = CASE WHEN situacao = 'SEM_RESULTADO' THEN 0 ELSE 10 END");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_motivo", "motivo_da_escolha IN ('SO_UMA_EDICAO_VALIDA', 'MAIOR_NOTA', 'DESEMPATE_POR_AREA', 'EDICAO_MAIS_RECENTE')");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_motivo_da_usada", "usada = (motivo_da_escolha IS NOT NULL)");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_notas_das_areas", "nota_redacao BETWEEN 0 AND 1000 AND nota_ciencias_da_natureza BETWEEN 0 AND 1000 AND nota_ciencias_humanas BETWEEN 0 AND 1000 AND nota_linguagens BETWEEN 0 AND 1000 AND nota_matematica BETWEEN 0 AND 1000");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_redacao", "faltou_a_redacao = (situacao_redacao IS NOT DISTINCT FROM 'AUSENTE')");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_sem_acrescimo", "valor_sem_acrescimo >= 0");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_sem_acrescimo_ausente", "(valor_sem_acrescimo IS NULL) = (valor_comparado IS NULL)");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_situacao", "situacao IN ('VALIDA', 'ELIMINADA', 'SEM_RESULTADO')");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_situacoes_das_areas", "situacao_redacao IN ('PRESENTE', 'AUSENTE') AND situacao_ciencias_da_natureza IN ('PRESENTE', 'AUSENTE') AND situacao_ciencias_humanas IN ('PRESENTE', 'AUSENTE') AND situacao_linguagens IN ('PRESENTE', 'AUSENTE') AND situacao_matematica IN ('PRESENTE', 'AUSENTE')");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_usada", "NOT usada OR situacao = 'VALIDA'");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_valor", "valor_comparado >= 0");
                    table.CheckConstraint("ck_edicoes_comparadas_na_nota_valor_ausente", "(situacao = 'SEM_RESULTADO') = (valor_comparado IS NULL)");
                    table.ForeignKey(
                        name: "fk_edicoes_comparadas_na_nota_participacao",
                        columns: x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id },
                        principalSchema: "selecao",
                        principalTable: "participacoes_na_classificacao",
                        principalColumns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "As edições do ENEM comparadas para dar a nota de cada participação, em um cálculo da classificação. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "classificados_nas_vagas",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que ocupou a vaga."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso da vaga."),
                    modalidade_da_vaga = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Modalidade a que a vaga pertence no quadro de vagas."),
                    modalidade_utilizada = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Modalidade pela qual a pessoa ocupou a vaga; difere da modalidade da vaga quando ela foi remanejada."),
                    ordem_do_preenchimento = table.Column<int>(type: "integer", nullable: false, comment: "Ordem em que a vaga foi preenchida na oferta, a partir de 1.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_classificados_nas_vagas", x => new { x.calculo_id, x.inscricao_id });
                    table.CheckConstraint("ck_classificados_nas_vagas_ordem", "ordem_do_preenchimento >= 1");
                    table.ForeignKey(
                        name: "fk_classificados_nas_vagas_participacao",
                        columns: x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id },
                        principalSchema: "selecao",
                        principalTable: "participacoes_na_classificacao",
                        principalColumns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_classificados_nas_vagas_utilizada",
                        columns: x => new { x.calculo_id, x.oferta_curso_origem_id, x.modalidade_utilizada },
                        principalSchema: "selecao",
                        principalTable: "vagas_da_oferta_no_calculo",
                        principalColumns: new[] { "calculo_id", "oferta_curso_origem_id", "modalidade" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_classificados_nas_vagas_vaga",
                        columns: x => new { x.calculo_id, x.oferta_curso_origem_id, x.modalidade_da_vaga },
                        principalSchema: "selecao",
                        principalTable: "vagas_da_oferta_no_calculo",
                        principalColumns: new[] { "calculo_id", "oferta_curso_origem_id", "modalidade" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "As vagas ocupadas em um cálculo da classificação, no máximo uma por inscrição. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "colocacoes_na_lista_de_espera",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso em que a pessoa espera vaga."),
                    modalidade = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Modalidade em que a pessoa espera vaga."),
                    colocacao = table.Column<int>(type: "integer", nullable: false, comment: "Colocação na lista da modalidade, a partir de 1, sem repetição, inclusive entre pessoas empatadas."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que espera vaga.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_colocacoes_na_lista_de_espera", x => new { x.calculo_id, x.oferta_curso_origem_id, x.modalidade, x.colocacao });
                    table.CheckConstraint("ck_colocacoes_na_lista_de_espera_colocacao", "colocacao >= 1");
                    table.ForeignKey(
                        name: "fk_colocacoes_na_lista_de_espera_participacao",
                        columns: x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id },
                        principalSchema: "selecao",
                        principalTable: "participacoes_na_classificacao",
                        principalColumns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_colocacoes_na_lista_de_espera_vaga",
                        columns: x => new { x.calculo_id, x.oferta_curso_origem_id, x.modalidade },
                        principalSchema: "selecao",
                        principalTable: "vagas_da_oferta_no_calculo",
                        principalColumns: new[] { "calculo_id", "oferta_curso_origem_id", "modalidade" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "As colocações na lista de espera de cada modalidade da oferta, em um cálculo da classificação. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "eliminacoes_da_classificacao",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que indicou a edição."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso."),
                    etapa_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Etapa do ENEM na versão publicada, guardada por valor."),
                    edicao_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da edição do ENEM eliminada."),
                    posicao_da_regra = table.Column<short>(type: "smallint", nullable: false, comment: "Posição da regra na lista de eliminações do processo, a partir de zero."),
                    regra_codigo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, comment: "Código da regra de eliminação."),
                    regra_versao = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, comment: "Versão da regra de eliminação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eliminacoes_da_classificacao", x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id, x.etapa_id, x.edicao_codigo, x.posicao_da_regra });
                    table.CheckConstraint("ck_eliminacoes_da_classificacao_posicao", "posicao_da_regra >= 0");
                    table.ForeignKey(
                        name: "fk_eliminacoes_da_classificacao_edicao",
                        columns: x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id, x.etapa_id, x.edicao_codigo },
                        principalSchema: "selecao",
                        principalTable: "edicoes_comparadas_na_nota",
                        principalColumns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id", "etapa_id", "edicao_codigo" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "As regras do edital que eliminam cada edição do ENEM comparada, em um cálculo da classificação. Só recebe linhas.");

            migrationBuilder.Sql("""
                DO $migration$
                DECLARE
                    regra record;
                BEGIN
                    FOR regra IN SELECT * FROM (VALUES
                        ('d0a00000-0000-7000-8000-000000000054'::uuid,
                         'ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA', 'v2', 'REGRA_ORDEM_ALOCACAO', '{}'::jsonb,
                         '["processam-se as 1ªs opções de todos os cursos, cada vaga na própria modalidade","a vaga que sobra é oferecida à 2ª opção, na mesma modalidade, com a mesma ordem de ocupação e de classificação da 1ª opção","ninguém classificado na 1ª opção perde a vaga","o remanejamento só alcança a vaga que sobra depois das duas opções, no momento declarado pelo processo","quem não é classificado em nenhuma opção vai à lista de espera do curso que indicou, com a 1ª opção antes da 2ª"]'::jsonb,
                         'UNI-REQ-0045, processamento da 1ª opção antes da 2ª; ordem declarada pelo processo no edital',
                         '21ca3428453518e0bd62e3d1319379bf35186d7812b39d0ae97c15472b156c4d'),
                        ('d0a00000-0000-7000-8000-000000000055'::uuid,
                         'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO', 'v1', 'REGRA_MOMENTO_REMANEJAMENTO', '{}'::jsonb,
                         '["a vaga só é remanejada depois de oferecida às duas opções, em todos os cursos","a vaga remanejada é oferecida primeiro às pessoas de 1ª opção e depois às de 2ª","os destinos são tentados na ordem do quadro de remanejamento do processo"]'::jsonb,
                         'UNI-REQ-0045, processamento da 1ª opção antes da 2ª; ordem declarada pelo processo no edital',
                         '9e2cbb7589ab2020222db0455e695714ed94ffe6cf1e948e3e7fdadf7cf8be02')
                    ) AS entradas(id, codigo, versao, tipo, declaracao, invariantes, base_legal, hash)
                    LOOP
                        IF EXISTS (SELECT 1 FROM selecao.regras_do_catalogo existente
                            WHERE existente.codigo = regra.codigo AND existente.versao = regra.versao
                              AND (existente.tipo IS DISTINCT FROM regra.tipo
                                OR existente.declaracao_da_regra IS DISTINCT FROM regra.declaracao
                                OR existente.invariantes IS DISTINCT FROM regra.invariantes
                                OR existente.base_legal IS DISTINCT FROM regra.base_legal
                                OR existente.hash IS DISTINCT FROM regra.hash)) THEN
                            RAISE EXCEPTION 'Definição divergente para a regra % versão %', regra.codigo, regra.versao;
                        END IF;
                        INSERT INTO selecao.regras_do_catalogo
                            (id, codigo, versao, tipo, declaracao_da_regra, invariantes, base_legal, hash, created_at, updated_at)
                        SELECT regra.id, regra.codigo, regra.versao, regra.tipo, regra.declaracao, regra.invariantes,
                               regra.base_legal, regra.hash, '2026-01-01 00:00:00+00'::timestamptz, NULL
                        WHERE NOT EXISTS (SELECT 1 FROM selecao.regras_do_catalogo existente
                            WHERE existente.codigo = regra.codigo AND existente.versao = regra.versao);
                    END LOOP;
                END
                $migration$;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_calculos_da_classificacao_versao",
                schema: "selecao",
                table: "calculos_da_classificacao",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_calculos_da_classificacao_numero",
                schema: "selecao",
                table: "calculos_da_classificacao",
                columns: new[] { "processo_seletivo_id", "item_do_edital", "ciclo_do_item", "numero_do_calculo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_classificados_nas_vagas_participacao",
                schema: "selecao",
                table: "classificados_nas_vagas",
                columns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id" });

            migrationBuilder.CreateIndex(
                name: "ix_classificados_nas_vagas_utilizada",
                schema: "selecao",
                table: "classificados_nas_vagas",
                columns: new[] { "calculo_id", "oferta_curso_origem_id", "modalidade_utilizada" });

            migrationBuilder.CreateIndex(
                name: "ix_classificados_nas_vagas_vaga",
                schema: "selecao",
                table: "classificados_nas_vagas",
                columns: new[] { "calculo_id", "oferta_curso_origem_id", "modalidade_da_vaga" });

            migrationBuilder.CreateIndex(
                name: "ux_classificados_nas_vagas_ordem",
                schema: "selecao",
                table: "classificados_nas_vagas",
                columns: new[] { "calculo_id", "oferta_curso_origem_id", "ordem_do_preenchimento" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_colocacoes_na_lista_de_espera_inscricao",
                schema: "selecao",
                table: "colocacoes_na_lista_de_espera",
                columns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id", "modalidade" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_edicoes_comparadas_na_nota_usada",
                schema: "selecao",
                table: "edicoes_comparadas_na_nota",
                columns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id", "etapa_id" },
                unique: true,
                filter: "usada");

            migrationBuilder.CreateIndex(
                name: "ix_inscricoes_no_calculo_inscricao",
                schema: "selecao",
                table: "inscricoes_no_calculo",
                column: "inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ix_participacoes_na_classificacao_eliminadas",
                schema: "selecao",
                table: "participacoes_na_classificacao",
                columns: new[] { "calculo_id", "oferta_curso_origem_id", "inscricao_id" },
                filter: "situacao = 'ELIMINADA'");

            migrationBuilder.CreateIndex(
                name: "ix_participacoes_na_classificacao_inscricao",
                schema: "selecao",
                table: "participacoes_na_classificacao",
                column: "inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ux_participacoes_na_classificacao_opcao",
                schema: "selecao",
                table: "participacoes_na_classificacao",
                columns: new[] { "calculo_id", "inscricao_id", "numero_da_opcao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_participacoes_na_classificacao_posicao",
                schema: "selecao",
                table: "participacoes_na_classificacao",
                columns: new[] { "calculo_id", "oferta_curso_origem_id", "posicao" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "classificados_nas_vagas",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "colocacoes_na_lista_de_espera",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "eliminacoes_da_classificacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "inscricoes_no_calculo",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "vagas_da_oferta_no_calculo",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "edicoes_comparadas_na_nota",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "participacoes_na_classificacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "ofertas_do_calculo",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "calculos_da_classificacao",
                schema: "selecao");

            migrationBuilder.Sql("""
                DELETE FROM selecao.regras_do_catalogo
                WHERE (codigo = 'ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA' AND versao = 'v2')
                   OR (codigo = 'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO' AND versao = 'v1');
                """);
        }
    }
}

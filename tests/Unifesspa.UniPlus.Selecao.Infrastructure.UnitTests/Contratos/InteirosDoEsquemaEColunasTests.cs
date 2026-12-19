namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class InteirosDoEsquemaEColunasTests
{
    private static readonly (string Arquivo, string Caminho, string Tabela, string Coluna)[] Campos =
    [
        ("documento", "/properties/versao", "versoes_configuracao", "numero_versao"),
        ("documento", "/properties/opcoesDeCurso/properties/numero", "processos_seletivos", "numero_de_opcoes_de_curso"),
        ("distribuicao-de-vagas", "/properties/vagasOfertadasBase", "configuracoes_de_vagas", "vagas_ofertadas_base"),
        ("distribuicao-de-vagas", "/properties/totalDeVagasDoEdital", "configuracoes_de_vagas", "total_de_vagas_do_edital"),
        ("distribuicao-de-vagas", "/$defs/modalidade/properties/quantidadeDeclarada", "modalidades_selecionadas", "quantidade_declarada"),
        ("distribuicao-de-vagas", "/$defs/vagasDaModalidade/properties/quantidade", "vagas_ofertadas", "quantidade"),
        ("exigencias", "/$defs/exigencia/properties/tamanhoMaximoBytes", "documentos_exigidos", "tamanho_maximo_bytes"),
        ("exigencias", "/$defs/prazoDeEmissao/properties/valor", "documentos_exigidos", "prazo_emissao_valor"),
        ("item-do-formulario", "/properties/ordem", "dados_dos_formularios", "ordem"),
        ("bancas", "/$defs/regraDeDeliberacao/properties/integrantes", "bancas_da_etapa", "regra_deliberacao_integrantes"),
        ("bancas", "/$defs/regraDeDeliberacao/properties/suplentes", "bancas_da_etapa", "regra_deliberacao_suplentes"),
        ("bancas", "/$defs/regraDeDeliberacao/properties/quorum", "bancas_da_etapa", "regra_deliberacao_quorum"),
        ("bancas", "/$defs/regraDeDeliberacao/properties/integrantes", "bancas_requeridas", "regra_deliberacao_integrantes"),
        ("bancas", "/$defs/regraDeDeliberacao/properties/suplentes", "bancas_requeridas", "regra_deliberacao_suplentes"),
        ("bancas", "/$defs/regraDeDeliberacao/properties/quorum", "bancas_requeridas", "regra_deliberacao_quorum"),
        ("regras-de-comprovacao", "/properties/quantidadeMinima", "regras_de_comprovacao", "quantidade_minima"),
        ("classificacao", "/properties/casasArredondamento", "configuracoes_classificacao", "casas_arredondamento"),
        ("formulario", "/$defs/grupo/properties/ordem", "grupos_dos_formularios", "ordem"),
        ("formulario", "/$defs/grupo/properties/minimo", "grupos_dos_formularios", "minimo"),
        ("formulario", "/$defs/grupo/properties/maximo", "grupos_dos_formularios", "maximo"),
        ("formulario", "/$defs/termoExigido/properties/versaoNumero", "termos_exigidos_formulario", "versao_numero"),
        ("cadastro-de-reserva", "/properties/numeroDaChamada", "cadastros_de_reserva", "numero_da_chamada"),
        ("cadastro-de-reserva", "/properties/pessoasDaReservaPorVaga", "cadastros_de_reserva", "pessoas_da_reserva_por_vaga"),
        ("motivo", "/properties/versaoDoEditalDeEntrada", "motivos_de_decisao_do_processo", "versao_do_edital_de_entrada"),
        ("coleta", "/properties/opcoesDosDados/items/properties/quantidadeMinimaDeEscolhas", "limites_de_escolhas_do_dado", "quantidade_minima_de_escolhas"),
        ("coleta", "/properties/opcoesDosDados/items/properties/quantidadeMaximaDeEscolhas", "limites_de_escolhas_do_dado", "quantidade_maxima_de_escolhas"),
    ];

    [Fact]
    public void InteirosDoEsquema_Maximos_ConferemComAsColunas()
    {
        foreach ((string Arquivo, string Caminho, string Tabela, string Coluna) campo in Campos)
        {
            string nome = $"{campo.Arquivo}.schema.json#{campo.Caminho} → {campo.Tabela}.{campo.Coluna}";
            string tipo = ModeloDaSelecao.PropriedadeDaColuna(campo.Tabela, campo.Coluna).GetColumnType()!;
            long maximo = MaximoDoEsquema(campo.Arquivo, campo.Caminho);
            // A pessoa candidata pode escolher somente uma ou duas opções de curso.
            if (campo.Caminho == "/properties/opcoesDeCurso/properties/numero")
                ConferirOpcoesDeCurso(maximo, tipo, nome);
            else if (campo.Caminho == "/properties/casasArredondamento")
                ConferirCasasArredondamento(maximo, tipo, nome);
            else
                maximo.Should().Be(MaximoDaColuna(tipo, nome), nome);
        }
        ConferirLimiteParaDocumento();
    }

    private static void ConferirCasasArredondamento(long maximo, string tipo, string nome)
    {
        maximo.Should().Be(ConfiguracaoClassificacao.CasasArredondamentoMaximo, nome);
        maximo.Should().BeLessThan(MaximoDaColuna(tipo, nome), nome);
    }

    private static void ConferirOpcoesDeCurso(long maximo, string tipo, string nome)
    {
        maximo.Should().Be(ProcessoSeletivo.MaximoDeOpcoesDeCurso, nome);
        maximo.Should().BeLessThan(MaximoDaColuna(tipo, nome), nome);
    }

    private static void ConferirLimiteParaDocumento()
    {
        // Para a forma DOCUMENTO, o domínio limita a 366 apresentações do mesmo documento.
        LeituraDoEsquemaDeTeste.LerCampo("regras-de-comprovacao.schema.json", "/then/properties/quantidadeMinima")["maximum"]!.GetValue<int>()
            .Should().Be(RegraDeComprovacao.QuantidadeMaximaDeApresentacoes, "regras-de-comprovacao.schema.json#/then/properties/quantidadeMinima");
    }

    private static long MaximoDaColuna(string tipo, string nome) => tipo switch
    {
        "integer" => int.MaxValue,
        "smallint" => short.MaxValue,
        _ => throw new InvalidOperationException($"Tipo de coluna inteiro não reconhecido para {nome}: {tipo}."),
    };

    private static long MaximoDoEsquema(string arquivo, string caminho)
    {
        JsonNode campo = LeituraDoEsquemaDeTeste.LerCampo(arquivo + ".schema.json", caminho);
        if (campo["enum"] is JsonArray valores) return valores.Max(static valor => valor!.GetValue<long>());
        if (campo["maximum"] is JsonNode maximo) return maximo.GetValue<long>();
        string referencia = campo["$ref"]!.GetValue<string>();
        string[] partes = referencia.Split('#');
        return LeituraDoEsquemaDeTeste.LerCampo(partes[0], partes[1])["maximum"]!.GetValue<long>();
    }

}

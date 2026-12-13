namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;

using AwesomeAssertions;

internal static class ConferenciaDoPreenchimento
{
    internal static void Conferir(JsonElement anterior, JsonElement formulario)
    {
        JsonElement[] linhas = [.. anterior.GetProperty("respostas").EnumerateArray()];
        JsonElement respostas = formulario.GetProperty("respostas");
        JsonElement[] informadas = [.. linhas.Where(static linha => linha.GetProperty("origem").GetString() == "INFORMADA")];
        string[] codigos = [.. informadas.Select(static linha => linha.GetProperty("codigo_do_dado").GetString()!),
            .. anterior.GetProperty("enderecos").EnumerateArray().Select(static linha => linha.GetProperty("codigo_do_dado").GetString()!)];
        respostas.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(codigos.Distinct());
        foreach (IGrouping<string, JsonElement> grupo in informadas.GroupBy(static linha => linha.GetProperty("codigo_do_dado").GetString()!))
            ConferirResposta(grupo, respostas.GetProperty(grupo.Key));
        ConferirDerivados(linhas, formulario.GetProperty("derivados"));
        ConferirEnderecos(anterior, respostas);
        ConferirAceites(anterior.GetProperty("aceites"), formulario.GetProperty("aceites"));
    }

    private static void ConferirDerivados(JsonElement[] linhas, JsonElement derivados)
    {
        IGrouping<string, JsonElement>[] grupos = [.. linhas.Where(static linha => linha.GetProperty("origem").GetString() == "CALCULADA")
            .GroupBy(static linha => linha.GetProperty("codigo_do_dado").GetString()!)];
        derivados.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(grupos.Select(static grupo => grupo.Key));
        foreach (IGrouping<string, JsonElement> grupo in grupos) ConferirResposta(grupo, derivados.GetProperty(grupo.Key));
    }

    private static void ConferirResposta(IGrouping<string, JsonElement> grupo, JsonElement resposta)
    {
        JsonElement[] linhas = [.. grupo];
        if (linhas[0].GetProperty("valor_cifrado").ValueKind != JsonValueKind.Null)
        {
            resposta.ValueKind.Should().NotBe(JsonValueKind.Null, $"a resposta cifrada {grupo.Key} deve estar presente");
            resposta.ToString().Should().NotBeNullOrWhiteSpace();
            return;
        }
        JsonElement esperado = linhas[0].GetProperty("posicao").ValueKind == JsonValueKind.Null
            ? Valor(linhas[0]) : JsonSerializer.SerializeToElement(linhas.Select(Valor).ToArray());
        JsonElement.DeepEquals(resposta, esperado).Should().BeTrue($"a resposta {grupo.Key} deve manter o valor gravado");
    }

    private static JsonElement Valor(JsonElement linha)
    {
        string tipo = linha.GetProperty("tipo").GetString()!;
        if (tipo == "MUNICIPIO" && linha.GetProperty("valor_rotulo").ValueKind != JsonValueKind.Null)
            return JsonSerializer.SerializeToElement(new { codigo = linha.GetProperty("valor_codigo").GetString(), rotulo = linha.GetProperty("valor_rotulo").GetString() });
        string coluna = tipo switch
        {
            "SIM_OU_NAO" => "valor_sim_ou_nao",
            "NUMERO" => "valor_numero",
            "DATA" => "valor_data",
            "TEXTO" => "valor_texto",
            "OPCAO" or "MUNICIPIO" => "valor_codigo",
            _ => throw new InvalidOperationException($"Tipo de resposta desconhecido: {tipo}.")
        };
        return linha.GetProperty(coluna);
    }

    private static void ConferirEnderecos(JsonElement anterior, JsonElement respostas)
    {
        JsonElement gravadas = anterior.GetProperty("comprovante").GetProperty("respostas");
        foreach (JsonElement endereco in anterior.GetProperty("enderecos").EnumerateArray())
        {
            string codigo = endereco.GetProperty("codigo_do_dado").GetString()!;
            JsonElement.DeepEquals(respostas.GetProperty(codigo), gravadas.GetProperty(codigo)).Should().BeTrue($"o endereço {codigo} deve permanecer igual");
        }
    }

    private static void ConferirAceites(JsonElement anteriores, JsonElement atuais)
    {
        JsonElement[] lista = [.. atuais.EnumerateArray()];
        lista.Length.Should().Be(anteriores.GetArrayLength());
        foreach (JsonElement aceite in anteriores.EnumerateArray())
        {
            JsonElement atual = lista.Single(item => item.GetProperty("codigo").GetString() == aceite.GetProperty("termo_codigo").GetString());
            atual.GetProperty("formularioCodigo").GetString().Should().Be("INSCRICAO");
            atual.GetProperty("versaoId").GetGuid().Should().Be(aceite.GetProperty("versao_id").GetGuid());
            atual.GetProperty("hashVersao").GetString().Should().Be(aceite.GetProperty("hash_versao").GetString());
        }
    }

    internal static void ConferirComprovante(JsonElement anterior, JsonElement atual)
    {
        JsonElement inscricao = atual.GetProperty("inscricao");
        inscricao.GetProperty("inscricaoId").GetGuid().Should().Be(anterior.GetProperty("id").GetGuid());
        inscricao.GetProperty("vale").GetBoolean().Should().BeTrue();
        JsonElement envio = inscricao.GetProperty("envio");
        JsonElement gravado = anterior.GetProperty("comprovante");
        envio.GetProperty("numeroInscricao").GetString().Should().Be(gravado.GetProperty("numero_inscricao").GetString());
        envio.GetProperty("hashIntegridade").GetString().Should().Be(gravado.GetProperty("hash_integridade").GetString()!.Trim());
    }
}

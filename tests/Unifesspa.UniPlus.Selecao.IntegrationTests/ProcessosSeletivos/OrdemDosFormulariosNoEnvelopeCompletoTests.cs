namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class OrdemDosFormulariosNoEnvelopeCompletoTests
{
    [Fact]
    public void CanonicalizarReidratarRecodificar_OrdemDeclarada_PreservaBytesEOrdem()
    {
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico();
        EntradaCanonicalizacao entrada = ExemploDeProcessoSeletivoEntrada.Entrada(processo);
        SnapshotCanonico ordinal = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(entrada);
        CodigoDoFormulario[] ordem = [CodigoDoFormulario.Criar("RECURSO_RESULTADO").Value!, CodigoDoFormulario.Criar("INSCRICAO").Value!];
        SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(entrada with { OrdemDosFormularios = ordem });
        VersaoConfiguracao versao = ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, congelado.Bytes);

        EnvelopeReidratado lido = ApoioDoEnvelopeCodec.AssertSerializacaoEReidratacao(processo, versao, congelado);

        lido.Configuracao.Coleta.Formularios.Select(formulario => formulario.Codigo.Valor).Should().Equal("RECURSO_RESULTADO", "INSCRICAO");
        HashCanonicalComputer.ComputeSha256Hex(congelado.Bytes).Should().NotBe(HashCanonicalComputer.ComputeSha256Hex(ordinal.Bytes));
    }

    [Fact]
    public void Canonicalizar_OrdemDeclarada_BateAReferenciaDaOrdemDeclarada()
    {
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico();
        EntradaCanonicalizacao entrada = ExemploDeProcessoSeletivoEntrada.Entrada(processo) with
        {
            OrdemDosFormularios = [CodigoDoFormulario.Criar("RECURSO_RESULTADO").Value!, CodigoDoFormulario.Criar("INSCRICAO").Value!],
        };
        byte[] atual = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(entrada).Bytes;
        const string nomeDaReferencia = "envelope-rico-ordem-declarada.json";
        byte[] esperado = File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "ProcessosSeletivos", "Fixtures", nomeDaReferencia));
        if (!atual.AsSpan().SequenceEqual(esperado))
        {
            string resultado = Unifesspa.UniPlus.TestSupport.ResultadoDeConferencia.Gravar(nomeDaReferencia, atual);
            atual.Should().Equal(esperado, Unifesspa.UniPlus.TestSupport.ResultadoDeConferencia.Mensagem(resultado,
                $"tests/Unifesspa.UniPlus.Selecao.IntegrationTests/ProcessosSeletivos/Fixtures/{nomeDaReferencia}"));
        }
    }
}

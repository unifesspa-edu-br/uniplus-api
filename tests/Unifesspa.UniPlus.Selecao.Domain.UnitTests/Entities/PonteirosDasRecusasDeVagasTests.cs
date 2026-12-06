namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

public sealed class PonteirosDasRecusasDeVagasTests
{
    [Fact]
    public void OfertasEModalidadesComPosicoesDiferentes_ApontaPosicaoEnviada()
    {
        DistribuicaoNoDocumento enviada = Distribuicao(3) with { Modalidades = [new(2, "AC", 6), new(7, "AC_PCD", 4)] };
        DistribuicoesLidas lidas = LeituraDasDistribuicoesDeVagas.Ler([Distribuicao(0, TextoDigitado), enviada], Cadastros());
        ConfiguracaoDistribuicaoVagas[] ofertas = [.. lidas.Adotadas.Select(static item => item.Distribuicao!)];
        PonteiroNoDocumento.Converter(RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(ofertas), lidas.Origem())
            .Select(r => (r.Field, r.Error.Code)).Should().Equal(
                ("/distribuicaoVagas/3/modalidades/7/codigo", ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza));
    }
}

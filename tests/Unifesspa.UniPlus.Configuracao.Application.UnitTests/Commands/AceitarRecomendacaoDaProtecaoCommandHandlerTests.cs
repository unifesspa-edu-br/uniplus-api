namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.CatalogoDeProtecaoDeTeste;

/// <summary>O aceite da recomendação da proteção de dados aprova o item e avisa quem aprova (ADR-0153).</summary>
public sealed class AceitarRecomendacaoDaProtecaoCommandHandlerTests
{
    private readonly ITipoDocumentoRepository _tipos = Substitute.For<ITipoDocumentoRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IAtoDaProtecaoDoCatalogoRepository _atos = Substitute.For<IAtoDaProtecaoDoCatalogoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly RegistroDeEmailsDeTeste _registro = new();

    [Fact(DisplayName = "Aceitar a recomendação aprova o tipo como sensível, grava e avisa o Representante do controlador")]
    public async Task Tipo_AceitaARecomendacao()
    {
        TipoDocumento laudo = TipoComAjusteRecomendado(ClassificacaoDeProtecao.Sensivel);
        _tipos.ObterPorIdAsync(laudo.Id, Arg.Any<CancellationToken>()).Returns(laudo);

        (Result resposta, IEnumerable<object> mensagens) = await AceitarTipoAsync(laudo.Id);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        laudo.ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Sensivel);
        laudo.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);
        ConferirAviso(mensagens);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private void ConferirAviso(IEnumerable<object> mensagens)
    {
        EntregarEmail entrega = mensagens.Should().ContainSingle().Which.Should().BeOfType<EntregarEmail>().Subject;
        EnviarEmail email = _registro.Emails.Should().ContainSingle().Subject;
        entrega.Should().Be(new EntregarEmail(email.MensagemId, email.Finalidade));
        string.Equals(email.Destinatario, Caroline, StringComparison.Ordinal).Should().BeTrue("o destinatário esperado foi registrado");
        email.Finalidade.Should().Be("catalogo.protecao.aceite");
        (email.CorpoTexto.Contains("Laudo médico complementar") && email.CorpoTexto.Contains("sensível") && !email.CorpoTexto.Contains(Isabella))
            .Should().BeTrue("o texto esperado não contém dados pessoais");
        string.Equals(email.Assunto, "Recomendação do Representante do controlador aceita no catálogo de tipos de documento e de dados do candidato", StringComparison.Ordinal)
            .Should().BeTrue("o assunto esperado foi registrado");
    }

    [Fact(DisplayName = "O aceite sobre o tipo alterado concorrentemente devolve conflito, descarta e não avisa ninguém")]
    public async Task Tipo_AlteradoConcorrentemente_DevolveConflito()
    {
        TipoDocumento laudo = TipoComAjusteRecomendado(ClassificacaoDeProtecao.Sensivel);
        _tipos.ObterPorIdAsync(laudo.Id, Arg.Any<CancellationToken>()).Returns(laudo);
        _unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(new DbUpdateConcurrencyException()));

        (Result resposta, IEnumerable<object> mensagens) = await AceitarTipoAsync(laudo.Id);

        resposta.Error!.Code.Should().Be(ProtecaoDoCatalogoErrorCodes.ConflitoDeConcorrencia);
        mensagens.Should().BeEmpty();
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "O nome do item vai escapado no HTML do aviso")]
    public async Task Tipo_NomeEscapadoNoHtml()
    {
        TipoDocumento tipo = TipoComAjusteRecomendado(ClassificacaoDeProtecao.Pessoal, nome: "Laudo <b>& cia</b>");
        _tipos.ObterPorIdAsync(tipo.Id, Arg.Any<CancellationToken>()).Returns(tipo);

        (_, IEnumerable<object> mensagens) = await AceitarTipoAsync(tipo.Id);

        mensagens.Should().ContainSingle().Which.Should().BeOfType<EntregarEmail>();
        (_registro.Emails.Single().CorpoHtml.Contains(WebUtility.HtmlEncode("Laudo <b>& cia</b>")) && !_registro.Emails.Single().CorpoHtml.Contains("<b>&"))
            .Should().BeTrue("o corpo HTML deve codificar o nome do item");
    }

    [Fact(DisplayName = "Aceitar o que não teve ajuste recomendado é recusado, sem gravar nem avisar")]
    public async Task Tipo_SemAjusteRecomendado_Recusa()
    {
        TipoDocumento laudo = NovoTipo();
        _tipos.ObterPorIdAsync(laudo.Id, Arg.Any<CancellationToken>()).Returns(laudo);

        (Result resposta, IEnumerable<object> mensagens) = await AceitarTipoAsync(laudo.Id);

        resposta.Error!.Code.Should().Be(ProtecaoDoCatalogoErrorCodes.SemRecomendacaoParaAceitar);
        mensagens.Should().BeEmpty();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O aceite vale para o dado de sistema e não muda o resto da definição")]
    public async Task Dado_DeSistema_AceitaARecomendacao()
    {
        DadoCandidato corRaca = CorRacaComAjusteRecomendado();
        _dados.ObterPorIdAsync(corRaca.Id, Arg.Any<CancellationToken>()).Returns(corRaca);
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([corRaca]);

        (Result resposta, IEnumerable<object> mensagens) = await AceitarDadoAsync(corRaca.Id);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        corRaca.Should().BeEquivalentTo(new { ClassificacaoProtecao = ClassificacaoDeProtecao.Sensivel, SemeadoPeloSistema = true, Codigo = "COR_RACA" });
        corRaca.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Aprovada);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<EntregarEmail>();
        (_registro.Emails.Count == 1 && _registro.Emails[0].CorpoTexto.Contains("dado")).Should().BeTrue("o texto esperado foi registrado uma vez");
        _atos.Received(1).Adicionar(Arg.Is<AtoDaProtecaoDoCatalogo>(ato =>
            ato.Ato == AtoDaProtecao.Aceite && ato.Cadastro == CadastroDoCatalogo.Dado && ato.ItemCodigo == "COR_RACA"
            && ato.ClassificacaoProtecao == ClassificacaoDeProtecao.Sensivel));
    }

    private static DadoCandidato CorRacaComAjusteRecomendado()
    {
        DadoCandidato corRaca = CriacaoDoDado.Criar(
            new DescritivoDoDado("COR_RACA", "Cor ou raça", "Descrição do dado."),
            OrigemDado.Declarado,
            "CAMPO_FORMULARIO:COR_RACA",
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal),
            sistema: true).Value!;
        corRaca.SolicitarAprovacaoDaProtecao(Isabella, Agora);
        corRaca.RecomendarAjusteDaProtecao(ClassificacaoDeProtecao.Sensivel, null, Caroline, Agora);

        return corRaca;
    }

    // O dado aceito não tem precedência, modelo nem modalidade que o use.
    private Task<(Result Resposta, IEnumerable<object> Mensagens)> AceitarDadoAsync(Guid dadoId)
    {
        IPrecedenciaFaseRepository precedencias = Substitute.For<IPrecedenciaFaseRepository>();
        precedencias.ListarVivasAsync(Arg.Any<CancellationToken>()).Returns([]);
        IModeloFormularioRepository modelos = Substitute.For<IModeloFormularioRepository>();
        modelos.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([]);
        IModalidadeRepository modalidades = Substitute.For<IModalidadeRepository>();
        modalidades.ListarVivasAsync(Arg.Any<CancellationToken>()).Returns([]);
        var alteracoes = new AlteracaoConferidaDoDado(_dados, precedencias, modelos, modalidades, _unitOfWork);

        return AceitarRecomendacaoDoDadoCandidatoCommandHandler.Handle(
            new AceitarRecomendacaoDoDadoCandidatoCommand(dadoId, [Caroline]), alteracoes, _atos, UsuarioIsabella(), Relogio(), _registro, CancellationToken.None);
    }

    [Fact(DisplayName = "O aceite do tipo registra o ato com a classificação aplicada e quem aceitou")]
    public async Task Tipo_RegistraOAceite()
    {
        TipoDocumento laudo = TipoComAjusteRecomendado(ClassificacaoDeProtecao.Sensivel);
        _tipos.ObterPorIdAsync(laudo.Id, Arg.Any<CancellationToken>()).Returns(laudo);

        await AceitarTipoAsync(laudo.Id);

        _atos.Received(1).Adicionar(Arg.Is<AtoDaProtecaoDoCatalogo>(a =>
            a.Ato == AtoDaProtecao.Aceite
            && a.Cadastro == CadastroDoCatalogo.TipoDocumento
            && a.ItemId == laudo.Id
            && a.ClassificacaoProtecao == ClassificacaoDeProtecao.Sensivel
            && a.ClassificacaoRecomendada == null
            && a.AtorContaId == Isabella
            && a.AtorNome == "Isabella Figueiredo"));
    }

    [Fact(DisplayName = "O aceite recusado não registra ato")]
    public async Task Tipo_Recusado_NaoRegistraAto()
    {
        TipoDocumento laudo = NovoTipo();
        _tipos.ObterPorIdAsync(laudo.Id, Arg.Any<CancellationToken>()).Returns(laudo);

        await AceitarTipoAsync(laudo.Id);

        _atos.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    private static TipoDocumento TipoComAjusteRecomendado(ClassificacaoDeProtecao recomendada, string nome = "Laudo médico complementar")
    {
        TipoDocumento tipo = NovoTipo(nome: nome);
        tipo.SolicitarAprovacaoDaProtecao(Isabella, Agora);
        tipo.RecomendarAjusteDaProtecao(recomendada, null, Caroline, Agora);
        return tipo;
    }

    private Task<(Result Resposta, IEnumerable<object> Mensagens)> AceitarTipoAsync(Guid id) =>
        AceitarRecomendacaoDoTipoDocumentoCommandHandler.Handle(
            new AceitarRecomendacaoDoTipoDocumentoCommand(id, [Caroline]), new AceiteDaRecomendacaoDoTipo(_tipos, _atos, _unitOfWork, Relogio()),
            UsuarioIsabella(), _registro, CancellationToken.None);
}
